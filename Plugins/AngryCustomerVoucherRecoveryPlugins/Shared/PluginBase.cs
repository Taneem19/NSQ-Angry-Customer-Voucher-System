using Microsoft.Xrm.Sdk;
using System;
using System.Security.Policy;

namespace Thsn.Plugins.Common
{
    public abstract class PluginBase : IPlugin
    {
        public void Execute(IServiceProvider serviceProvider)
        {
            Run(new PluginContext(serviceProvider));   // a new object for every request
        }

        protected abstract void Run(PluginContext ctx);
    }

    // Everything one request needs. Never store this in a field of the plugin class.
    public sealed class PluginContext
    {
        public IPluginExecutionContext Context { get; }
        public ITracingService Tracing { get; }
        public IOrganizationService Service { get; }        // calling user
        public IOrganizationService SystemService { get; }  // system

        public PluginContext(IServiceProvider sp)
        {
            Context = (IPluginExecutionContext)sp.GetService(typeof(IPluginExecutionContext));
            Tracing = (ITracingService)sp.GetService(typeof(ITracingService));
            var factory = (IOrganizationServiceFactory)sp.GetService(typeof(IOrganizationServiceFactory));
            Service = factory.CreateOrganizationService(Context.UserId);
            SystemService = factory.CreateOrganizationService(null);
        }

        public Entity Target =>
            Context.InputParameters.Contains("Target") ? Context.InputParameters["Target"] as Entity : null;

        public bool IsStep(string message, string table, int stage) =>
            Context.MessageName == message && Context.PrimaryEntityName == table && Context.Stage == stage;
    }
}
