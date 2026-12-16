using System;
using Injectra.Lifecycle;

namespace Injectra.Godot.Tests;

public partial class ProjectScopeProbe : InjectraProjectScope
{
	public Action<ContainerBuilder>? ConfigureRegistrations { get; set; }
	internal bool RegisterManualPhysics { get; set; }
	internal int LifecycleConfigurations { get; private set; }

	protected override void Configure(ContainerBuilder builder) => ConfigureRegistrations?.Invoke(builder);

	protected override void ConfigureLifecycle(InjectraLifecycle lifecycle)
	{
		LifecycleConfigurations++;
		if (RegisterManualPhysics)
			lifecycle.RegisterPhase<IPhysicsTickable, double>(static (service, delta) => service.PhysicsTick(delta));
	}
}
