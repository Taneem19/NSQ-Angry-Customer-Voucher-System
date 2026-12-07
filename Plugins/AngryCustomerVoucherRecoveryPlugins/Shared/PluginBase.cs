using Microsoft.Xrm.Sdk;
using System;
using System.Security.Policy;

namespace Thsn.Plugins.Common
{
    public abstract class PluginBase : IPlugin
    {
        protected IPluginExecutionContext Context;
        protected ITracingService Tracing;
        protected IOrganizationService Service;        // runs as the calling user
        protected IOrganizationService SystemService;  // runs as system

        public void Execute(IServiceProvider serviceProvider)
        {
            Context = (IPluginExecutionContext)serviceProvider.GetService(typeof(IPluginExecutionContext));
            Tracing = (ITracingService)serviceProvider.GetService(typeof(ITracingService));
            var factory = (IOrganizationServiceFactory)serviceProvider.GetService(typeof(IOrganizationServiceFactory));
            Service = factory.CreateOrganizationService(Context.UserId);
            SystemService = factory.CreateOrganizationService(null);

            Run();
        }

        protected abstract void Run();

        protected Entity Target =>
            Context.InputParameters.Contains("Target") ? Context.InputParameters["Target"] as Entity : null;

        protected bool IsStep(string message, string table, int stage) =>
            Context.MessageName == message && Context.PrimaryEntityName == table && Context.Stage == stage;
    }
}
