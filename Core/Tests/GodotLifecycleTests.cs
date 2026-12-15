using System;
using System.Threading.Tasks;
using Godot;
using Injectra.Lifecycle;

namespace Injectra.Godot.Tests;

internal static class GodotLifecycleTests
{
	public static async Task Run(Node parent)
	{
		var project = InjectraProjectScope.Active!;
		var root = new LifecycleScopeProbe();
		parent.AddChild(root);
		Check(root.State.Initializations == 1 && root.State.Injected && !root.State.ReadyAtInitialization,
			"Scene initialization must follow injection and must not require Ready.");
		var manager = project.Container.Resolve<InjectraLifecycle>();
		Check(ReferenceEquals(manager, root.Container.Resolve<InjectraLifecycle>()), "Scene scopes must share the project manager.");
		var source = new LifecycleScopeProbe();
		using var scene = new PackedScene();
		Check(scene.Pack(source) == Error.Ok, "Packing a lifecycle scope scene failed.");
		source.Free();
		var factoryScope = root.Container.Resolve<SceneFactory>().Instantiate<LifecycleScopeProbe>(scene, root);
		Check(factoryScope.State.Initializations == 1 && !factoryScope.State.InTreeAtInitialization,
			"Factory scope initialization must follow injection before AddChild.");
		factoryScope.Free();
		var child = new LifecycleScopeProbe();
		root.AddChild(child);
		Check(child.State.Initializations == 1 && !child.State.ReadyAtInitialization, "Child preparation must inject before initialization.");
		Check(ReferenceEquals(manager, child.Container.Resolve<InjectraLifecycle>()), "The hierarchy must share one manager.");

		project._Process(0.125);
		project._PhysicsProcess(0.025);
		Check(root.State.Frames == 1 && child.State.Frames == 1, "Frame dispatch must not repeat inherited participants.");
		Check(child.State.LastFrameDelta == 0.125 && child.State.LastPhysicsDelta == 0.025, "Godot deltas must reach the registered interfaces.");
		child._Process(0.5);
		child._PhysicsProcess(0.5);
		Check(child.State.Frames == 1 && child.State.PhysicsFrames == 1, "Child callbacks must not dispatch the manager again.");
		var closedState = child.State;
		child.Free();
		project._Process(0.1);
		Check(closedState.Frames == 1 && closedState.Disposals == 1, "Closed scopes must stop receiving updates and dispose owned services.");

		LifecycleScopeProbe? created = null;
		root.State.OnFrame = () =>
		{
			root.State.OnFrame = null;
			created = new LifecycleScopeProbe();
			root.AddChild(created);
			Check(created.State.Injected && created.State.Initializations == 0, "Creation during Tick must inject immediately and defer initialization.");
		};
		project._Process(0.1);
		Check(created is not null && created.State.Initializations == 1 && created.State.Frames == 0,
			"Deferred child initialization must finish after traversal and before the next frame.");
		child = created!;
		project._Process(0.1);
		Check(child.State.Frames == 1, "The new scope must receive the next frame.");

		var frameStart = root.State.Frames;
		var childFrameStart = child.State.Frames;
		var physicsStart = root.State.PhysicsFrames;
		await parent.ToSignal(parent.GetTree(), SceneTree.SignalName.ProcessFrame);
		await parent.ToSignal(parent.GetTree(), SceneTree.SignalName.ProcessFrame);
		await parent.ToSignal(parent.GetTree(), SceneTree.SignalName.PhysicsFrame);
		await parent.ToSignal(parent.GetTree(), SceneTree.SignalName.PhysicsFrame);
		Check(root.State.Frames > frameStart && root.State.PhysicsFrames > physicsStart, "Real Godot callbacks must drive both phases.");
		Check(root.State.Frames - frameStart == child.State.Frames - childFrameStart, "Real engine frames must dispatch each scope exactly once.");

		var frameOnlyInitialization = new LifecycleScopeProbe { ExposeFrame = false, ExposePhysics = false };
		root.AddChild(frameOnlyInitialization);
		project._Process(0.1);
		project._PhysicsProcess(0.02);
		Check(frameOnlyInitialization.State.Initializations == 1 && frameOnlyInitialization.State.Frames == 0
			&& frameOnlyInitialization.State.PhysicsFrames == 0, "Implemented but unregistered interfaces must not participate.");
		frameOnlyInitialization.Free();

		var failed = new LifecycleScopeProbe { FailInjection = true };
		try
		{
			failed.Prepare(parentContainer: root.Container);
			throw new InvalidOperationException("Expected injection failure.");
		}
		catch (InjectionException)
		{
		}
		Check(failed.State.Initializations == 0 && failed.State.Disposals == 1, "Failed scope injection must dispose without initialization.");
		failed.Free();
		failed = new LifecycleScopeProbe { FailInitialization = true };
		try
		{
			failed.Prepare(parentContainer: root.Container);
			throw new InvalidOperationException("Expected initialization failure.");
		}
		catch (InvalidOperationException error) when (error.Message == "Initialization failed.")
		{
		}
		Check(failed.State.Disposals == 1, "Failed child initialization must clean up its container.");
		failed.Free();
		project._Process(0.1);
		root.Free();
		Check(child.State.Disposals == 1, "Scene shutdown must dispose child services.");
		await QueueFreeDuringFrameClosesBranch(parent);
		RemoveBranchDuringPhysics(parent, project);
		GD.Print("PASS: Godot frame/physics lifecycle, prepare-before-initialize, child creation during Tick and shutdown.");
	}

	private static async Task QueueFreeDuringFrameClosesBranch(Node parent)
	{
		var level = new LifecycleScopeProbe();
		var child = new LifecycleScopeProbe();
		parent.AddChild(level);
		level.AddChild(child);
		var levelState = level.State;
		var childState = child.State;
		levelState.OnFrame = level.QueueFree;

		var tree = parent.GetTree();
		await parent.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
		await parent.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
		Check(!GodotObject.IsInstanceValid(level) && !GodotObject.IsInstanceValid(child), "QueueFree must release the whole branch.");
		Check(levelState.Disposals == 1 && childState.Disposals == 1, "Each scope must dispose its owned services once.");

		var childFrames = childState.Frames;
		await parent.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
		Check(levelState.Frames == 1 && childState.Frames == childFrames, "Freed scopes must stop receiving frame callbacks.");
	}

	private static void RemoveBranchDuringPhysics(Node parent, InjectraProjectScope project)
	{
		var level = new LifecycleScopeProbe();
		var child = new LifecycleScopeProbe();
		var sibling = new LifecycleScopeProbe();
		parent.AddChild(level);
		level.AddChild(child);
		parent.AddChild(sibling);

		var levelState = level.State;
		var childState = child.State;
		var childDisposedFirst = false;
		levelState.OnDispose = () => childDisposedFirst = childState.Disposals == 1;
		levelState.OnPhysics = () => parent.RemoveChild(level);
		project._PhysicsProcess(0.02);
		Check(childDisposedFirst && levelState.Disposals == 1, "Removing a level must dispose child services before level services.");

		var childTicks = childState.PhysicsFrames;
		project._PhysicsProcess(0.02);
		Check(levelState.PhysicsFrames == 1 && childState.PhysicsFrames == childTicks, "Removed scopes must stop receiving physics ticks.");
		Check(sibling.State.PhysicsFrames == 2, "Removing a branch must not interrupt sibling ticks.");

		level.Free();
		Check(levelState.Disposals == 1 && childState.Disposals == 1, "Freeing the detached branch must not repeat disposal.");
		sibling.Free();
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
			throw new InvalidOperationException(message);
	}
}
