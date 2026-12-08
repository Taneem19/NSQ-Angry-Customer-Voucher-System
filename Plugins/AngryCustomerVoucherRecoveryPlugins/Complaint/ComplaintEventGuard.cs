using Microsoft.Xrm.Sdk;
using System;
using Thsn.Plugins.Common;

namespace AngryCustomerVoucherRecoveryPlugins.Complaint
{
    public class ComplaintEventGuard : PluginBase
    {
        private const string Table = "thsn_complaintevent";
        private const string NotifiedColumn = "thsn_notified";

        protected override void Run(PluginContext ctx)
        {
            try
            {
                ctx.Tracing.Trace("ComplaintEventGuard started.");

                // Validate entity
                if (ctx.Context.PrimaryEntityName != Table)
                {
                    return;
                }

                // Handle Delete
                if (ctx.Context.MessageName.Equals(
                    "Delete",
                    StringComparison.OrdinalIgnoreCase))
                {
                    ctx.Tracing.Trace("Delete operation detected.");

                    throw new InvalidPluginExecutionException(
                        "Complaint Event records cannot be deleted.");
                }

                // Handle Update
                if (ctx.Context.MessageName.Equals(
                    "Update",
                    StringComparison.OrdinalIgnoreCase))
                {
                    ctx.Tracing.Trace("Update operation detected.");

                    if (ctx.Target == null)
                    {
                        ctx.Tracing.Trace("Target is null.");
                        return;
                    }

                    bool onlyNotifiedChanged =
                        ctx.Target.Attributes.Count == 1 &&
                        ctx.Target.Attributes.Contains(NotifiedColumn);

                    if (!onlyNotifiedChanged)
                    {
                        ctx.Tracing.Trace(
                            "User attempted to modify protected fields.");

                        throw new InvalidPluginExecutionException(
                            "Complaint Event records are read-only. Only the Notified field can be updated.");
                    }

                    ctx.Tracing.Trace(
                        "Only Notified field updated. Update allowed.");
                }

                ctx.Tracing.Trace(
                    "ComplaintEventGuard completed successfully.");
            }
            catch (InvalidPluginExecutionException)
            {
                throw;
            }
            catch (Exception ex)
            {
                ctx.Tracing.Trace(
                    $"Unexpected error: {ex}");

                throw new InvalidPluginExecutionException(
                    "An unexpected error occurred while validating Complaint Event records.");
            }
        }
    }
}