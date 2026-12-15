using System;

namespace Injectra.Godot.Tests;

public partial class ScopeInstallerProbe : ResourceInstaller
{
	public InjectionDependency Dependency { get; } = new();
	public Action<ContainerBuilder>? ConfigureRegistrations { get; set; }

	public override void Install(ContainerBuilder builder)
	{
		builder.RegisterInstance(Dependency);
		ConfigureRegistrations?.Invoke(builder);
	}
}
