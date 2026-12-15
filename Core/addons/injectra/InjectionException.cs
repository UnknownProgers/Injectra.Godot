#nullable enable

using System;
using Godot;

namespace Injectra.Godot;

/// <summary>Identifies the stage at which method injection failed.</summary>
public enum InjectionFailureReason
{
	/// <summary>No structured reason was supplied.</summary>
	Unknown,
	/// <summary>One class declared multiple injection methods.</summary>
	MultipleMethods,
	/// <summary>An injection method has an unsupported signature.</summary>
	InvalidMethod,
	/// <summary>A method argument could not be resolved.</summary>
	DependencyResolutionFailed,
	/// <summary>The injection method threw an exception.</summary>
	MethodThrew
}

/// <summary>Reports an invalid injection method or a failure while injecting its dependencies.</summary>
public sealed class InjectionException : Exception
{
	/// <summary>Creates an injection error with an optional underlying cause.</summary>
	public InjectionException(string message, Exception? innerException = null) : base(message, innerException)
	{
	}

	internal InjectionException(string message, InjectionFailureReason reason, object target, Type declaringType,
		string? methodName = null, Type? dependencyType = null, Exception? innerException = null) : base(message, innerException)
	{
		Reason = reason;
		TargetType = target.GetType();
		DeclaringType = declaringType;
		MethodName = methodName;
		DependencyType = dependencyType;
		if (target is Node node && GodotObject.IsInstanceValid(node) && node.IsInsideTree())
			NodePath = node.GetPath().ToString();
	}

	/// <summary>Gets the cause of the injection failure.</summary>
	public InjectionFailureReason Reason { get; }

	/// <summary>Gets the runtime type of the injection target.</summary>
	public Type? TargetType { get; }

	/// <summary>Gets the class declaring the injection method or conflicting methods.</summary>
	public Type? DeclaringType { get; }

	/// <summary>Gets the method name when a single method is known.</summary>
	public string? MethodName { get; }

	/// <summary>Gets the requested argument type when resolution failed.</summary>
	public Type? DependencyType { get; }

	/// <summary>Gets the absolute path at failure time, or null for detached nodes and other targets.</summary>
	public string? NodePath { get; }

	internal static InjectionException ResolutionFailed(object target, Type declaring, string method, Type dependency, Exception error) =>
		new($"Cannot resolve {dependency} for {declaring}.{method} on {target.GetType()}.",
			InjectionFailureReason.DependencyResolutionFailed, target, declaring, method, dependency, error);

	internal static InjectionException InvocationFailed(object target, Type declaring, string method, Exception error) =>
		new($"Injection method {declaring}.{method} on {target.GetType()} failed.",
			InjectionFailureReason.MethodThrew, target, declaring, method, innerException: error);
}
