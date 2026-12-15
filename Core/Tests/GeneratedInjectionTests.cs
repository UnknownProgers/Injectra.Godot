using System;
using System.Collections.Generic;
using Godot;
using Injectra.Godot.Generation;

namespace Injectra.Godot.Tests;

internal static class GeneratedInjectionTests
{
	internal static void Run(Node parent)
	{
		GeneratedCallsUseTypedResolution();
		GeneratedCallsUseChildOverrides();
		FailuresPreserveTheirCauses(parent);
		DerivedNodesGenerateACompletePlan();
		OverridesRunOnceWithOrWithoutRepeatedAttribute();
		InjectionNode.Created.Clear();
		GD.Print("PASS: generated method injection, typed resolution, child overrides, errors and inherited plans.");
	}

	private static void GeneratedCallsUseTypedResolution()
	{
		var dependency = new InjectionDependency();
		var resolver = new TypedResolver(dependency);
		var injector = new MethodInjector(resolver);
		var node = new InjectionNode();
		Check(node is IGeneratedInjectable, "The real Godot build must generate an injection implementation.");

		injector.Inject(node);
		injector.Inject(node);

		Check(ReferenceEquals(node.Dependency, dependency), "The generated call must inject the supplied dependency.");
		Check(resolver.Calls == 2, "Every injection must resolve arguments again through the typed API.");
		node.Free();
		Throws<ObjectDisposedException>(() => injector.Inject(node));
	}

	private static void GeneratedCallsUseChildOverrides()
	{
		var original = new InjectionDependency();
		var replacement = new InjectionDependency();
		var builder = new ContainerBuilder();
		builder.RegisterInstance(original);
		using var root = builder.Build();
		using var child = root.CreateChild(local => local.RegisterInstance(replacement));
		var node = new InjectionNode();

		new MethodInjector(child).Inject(node);

		Check(ReferenceEquals(node.Dependency, replacement), "Generated calls must preserve the requesting child's overrides.");
		node.Free();
	}

	private static void FailuresPreserveTheirCauses(Node parent)
	{
		using var empty = new ContainerBuilder("Level").Build();
		var node = new GeneratedDerivedProbe();
		var resolutionError = Throws<InjectionException>(() => new MethodInjector(empty).Inject(node));
		Check(resolutionError.Reason == InjectionFailureReason.DependencyResolutionFailed && resolutionError.NodePath is null,
			"Detached nodes have no scene-tree path.");
		Check(resolutionError.TargetType == typeof(GeneratedDerivedProbe) && resolutionError.DeclaringType == typeof(InjectionNode)
		      && resolutionError.MethodName == "Construct" && resolutionError.DependencyType == typeof(InjectionDependency),
			"Inherited injection failures must distinguish the runtime target from the class declaring the method.");
		Check(resolutionError.InnerException is ResolutionException { Reason: FailureReason.ServiceNotRegistered, ContainerName: "Level" }
		      && resolutionError.Message.Contains("Construct"),
			"Generated resolution errors must preserve their cause and identify the injection method.");

		var resolver = new TypedResolver(new InjectionDependency());
		parent.AddChild(node);
		var path = node.GetPath().ToString();
		node.FailInjection = true;
		var methodError = Throws<InjectionException>(() => new MethodInjector(resolver).Inject(node));
		node.Free();
		Check(methodError.Reason == InjectionFailureReason.MethodThrew && methodError.DependencyType is null && methodError.NodePath == path,
			"The exception must preserve the attached node path after cleanup.");
		Check(methodError.InnerException is InvalidOperationException { Message: "Deliberate injection failure." },
			"Generated method errors must preserve the original user exception.");
	}

	private static void DerivedNodesGenerateACompletePlan()
	{
		var dependency = new InjectionDependency();
		var resolver = new TypedResolver(dependency);
		var node = new GeneratedDerivedProbe();

		new MethodInjector(resolver).Inject(node);

		Check(ReferenceEquals(node.Dependency, dependency) && node.AdditionalCalls == 1,
			"The generated derived plan must execute both base and derived injection methods once.");
		node.Free();
	}

	private static void OverridesRunOnceWithOrWithoutRepeatedAttribute()
	{
		var dependency = new InjectionDependency();
		var resolver = new TypedResolver(dependency);
		var injector = new MethodInjector(resolver);
		foreach (var node in new GeneratedVirtualProbe[] { new GeneratedOverrideProbe(), new GeneratedMarkedOverrideProbe() })
		{
			injector.Inject(node);
			Check(node.Calls == 1 && ReferenceEquals(node.Dependency, dependency),
				"A generated virtual override must run once, whether or not it repeats Inject.");
			node.Free();
		}
		Check(resolver.Calls == 2, "The two generated overrides must each resolve their dependency once.");
	}

	private static void Check(bool condition, string message)
	{
		if (!condition)
			throw new InvalidOperationException(message);
	}

	private static T Throws<T>(Action action) where T : Exception
	{
		try
		{
			action();
		}
		catch (T error)
		{
			return error;
		}
		throw new InvalidOperationException($"Expected {typeof(T).Name}.");
	}

	private sealed class TypedResolver(InjectionDependency dependency) : IResolver
	{
		public int Calls { get; private set; }

		public T Resolve<T>()
		{
			Calls++;
			return (T)(object)dependency;
		}

		public object Resolve(Type serviceType) => throw new InvalidOperationException("Generated injection must not use reflection's Type-based resolution.");
		public IReadOnlyList<T> ResolveAll<T>() => throw new NotSupportedException();
		public IReadOnlyList<object> ResolveAll(Type serviceType) => throw new NotSupportedException();
	}
}
