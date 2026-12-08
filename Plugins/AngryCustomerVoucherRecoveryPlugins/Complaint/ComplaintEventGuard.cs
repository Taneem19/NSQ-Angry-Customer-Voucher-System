using Microsoft.Xrm.Sdk;
using System;
using Thsn.Plugins.Common;

namespace AngryCustomerVoucherRecoveryPlugins.Voucher
{
    // Prevent users from updating or deleting
    // Complaint Event records.
    // Only Notified field can be updated.
    public class ComplaintEventGuard : PluginBase
    {
        private const string Table = "thsn_complaintevent";
        private const string NotifiedColumn = "thsn_notified";

        protected override void Run()
        {
            // Handle Delete
            if (IsMessage("Delete"))
            {
                Tracing.Trace("Delete operation detected.");

                throw new InvalidPluginExecutionException(
                    "Complaint Event records cannot be deleted.");
            }

            // Handle Update
            if (IsMessage("Update"))
            {
                Tracing.Trace("Update operation detected.");

                if (Target == null)
                {
                    Tracing.Trace("Target is null.");
                    return;
                }

                // Allow only Notified column update
                bool onlyNotifiedChanged =
                    Target.Attributes.Count == 1 &&
                    Target.Attributes.Contains(NotifiedColumn);

                if (!onlyNotifiedChanged)
                {
                    Tracing.Trace(
                        "User attempted to modify protected fields.");

                    throw new InvalidPluginExecutionException(
                        "Complaint Event records are read-only. Only the Notified field can be updated.");
                }

                Tracing.Trace(
                    "Only Notified field updated. Update allowed.");
            }
        }

        private bool IsMessage(string message)
        {
            return Context.MessageName.Equals(
                message,
                StringComparison.OrdinalIgnoreCase);
        }
    }
}