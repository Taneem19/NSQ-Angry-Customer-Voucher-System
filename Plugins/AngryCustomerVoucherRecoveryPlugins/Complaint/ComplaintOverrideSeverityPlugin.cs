using Microsoft.Xrm.Sdk;
using Thsn.Plugins.Common;

namespace AngryCustomerVoucherRecoveryPlugins.Complaint
{
    // Keeps Effective Severity in line with Overridden Severity (SV-03, C9).
    // Step: Update, Complaint, PreOperation, filtering attribute thsn_overriddenseverity.
    // Pre-image "PreImage": thsn_calculatedseverity
    public class ComplaintOverrideSeverityPlugin : PluginBase
    {
        protected override void Run(PluginContext ctx)
        {
            ctx.Tracing.Trace("O1. Started");
            Entity target = ctx.Target;

            // Only runs when the override column is part of this save
            if (target == null || !target.Contains("thsn_overriddenseverity"))
                return;

            OptionSetValue overridden = target.GetAttributeValue<OptionSetValue>("thsn_overriddenseverity");

            // C9: an override to Minor is not allowed
            if (overridden != null && overridden.Value == SeverityCalculator.Minor)
                throw new InvalidPluginExecutionException(
                    "Severity cannot be overridden to Minor. Reject the complaint with comments instead.");

            // Calculated severity: from this save if sent, else from the saved record
            OptionSetValue calculated = null;
            if (target.Contains("thsn_calculatedseverity"))
                calculated = target.GetAttributeValue<OptionSetValue>("thsn_calculatedseverity");
            else if (ctx.Context.PreEntityImages.Contains("PreImage"))
                calculated = ctx.Context.PreEntityImages["PreImage"]
                    .GetAttributeValue<OptionSetValue>("thsn_calculatedseverity");

            ctx.Tracing.Trace("O2. Override null? " + (overridden == null)
                + ", Calculated null? " + (calculated == null));

            int effective;
            if (overridden != null)
                effective = overridden.Value;
            else if (calculated != null)
                effective = calculated.Value;      // override removed: back to calculated
            else
                return;                            // nothing to set

            target["thsn_effectiveseverity"] = new OptionSetValue(effective);
            ctx.Tracing.Trace("O3. Effective Severity: " + effective);
        }
    }
}