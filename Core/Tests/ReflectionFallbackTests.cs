using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Injectra.Godot.Generation;

namespace Injectra.Godot.Tests;

internal static partial class ReflectionFallbackTests
{
	internal static void Run()
	{
		var dependency = new InjectionDependency();
		var builder = new ContainerBuilder();
		builder.RegisterInstance(dependency);
		using var container = builder.Build();
		var node = new Leaf();
		try
		{
			if ((object)node is IGeneratedInjectable)
				throw new InvalidOperationException("Nested test types must exercise reflection fallback.");
			var injector = new MethodInjector(container);
			var overloaded = new OverloadedTarget<InjectionDependency>();
			injector.Inject(overloaded);
			if (!ReferenceEquals(overloaded.Received, dependency))
				throw new InvalidOperationException("Fallback must invoke the marked generic overload.");

			var probe = new ArgumentProbe();
			injector.Inject(probe);
			if (probe.Arguments.Length != 5 || probe.Arguments.Any(argument => !ReferenceEquals(argument, dependency)))
				throw new InvalidOperationException("Fallback must pass all arguments beyond the inline buffer capacity.");

			injector.Inject(node);
			injector.Inject(node);
			if (!ReferenceEquals(node.Dependency, dependency)
			    || !node.Calls.SequenceEqual(["Override", "Leaf", "Override", "Leaf"]))
				throw new InvalidOperationException("Fallback must preserve user ancestry, overrides, order and cached repeated injection above Node2D.");

			var replacement = new InjectionDependency();
			using var child = container.CreateChild(local => local.RegisterInstance(replacement));
			new MethodInjector(child).Inject(node);
			if (!ReferenceEquals(node.Dependency, replacement))
				throw new InvalidOperationException("A shared reflection plan must resolve arguments from the current child.");

			injector.Inject(node);
			if (!ReferenceEquals(node.Dependency, dependency))
				throw new InvalidOperationException("A child override must not leak into the parent injector.");
		}
		finally
		{
			node.Free();
		}
		GD.Print("PASS: reflection fallback preserves user inheritance above Godot framework classes.");
	}

	private sealed class OverloadedTarget<T>
	{
		internal object? Received { get; private set; }

		[Inject]
		public void Construct(T value) => Received = value;

		public void Construct(InjectionDependency value) => throw new InvalidOperationException("Wrong overload.");
	}

	private sealed class ArgumentProbe
	{
		internal InjectionDependency[] Arguments { get; private set; } = [];

		[Inject]
		public void Construct(InjectionDependency a, InjectionDependency b, InjectionDependency c, InjectionDependency d, InjectionDependency e)
		{
			Arguments = [a, b, c, d, e];
		}
	}

	private partial class Base : Node2D
	{
		internal List<string> Calls { get; } = [];
		internal InjectionDependency? Dependency { get; set; }

		[Inject]
		public virtual void Construct(InjectionDependency dependency) => throw new InvalidOperationException("The override must replace this slot.");
	}

	private partial class Middle : Base
	{
		public override void Construct(InjectionDependency dependency)
		{
			Dependency = dependency;
			Calls.Add("Override");
		}
	}

	private partial class Leaf : Middle
	{
		[Inject]
		public void Additional() => Calls.Add("Leaf");
	}
}
