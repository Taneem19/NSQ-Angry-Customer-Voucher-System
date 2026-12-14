using Microsoft.Xrm.Sdk;
using System;
using Thsn.Plugins.Common;
using Thsn.Plugins.Shared;

namespace AngryCustomerVoucherRecoveryPlugins.Voucher
{

    // First issuance attempt (VI-01, VI-07).
    // Registered as an ASYNCHRONOUS PostOperation step on Update of thsn_complaint,
    // it calls the Custom API thsn_IssueVoucher.
    public class IssueOnApprovedPlugin : PluginBase
    {
        protected override void Run(PluginContext ctx)
        {
            ctx.Tracing.Trace("IssueOnApprovedPlugin started.");

            // STEP 1: Read the updated Complaint.
            Entity target = ctx.Target;

            if (target == null)
            {
                return;
            }
            // STEP 2: Continue only when the new status is Approved.

            OptionSetValue status =

                target.GetAttributeValue<OptionSetValue>("statuscode");
            if (status == null ||

                status.Value != BusinessConstants.ComplaintStatusReason.Approved)
            {

                ctx.Tracing.Trace("Status is not Approved. Nothing to do.");
                return;
            }

            // STEP 3: Call the Custom API for this Complaint.
            try
            {
                OrganizationRequest request =
                    new OrganizationRequest("thsn_IssueVoucher");
                request["thsn_Complaint"] =
                    new EntityReference("thsn_complaints", ctx.Context.PrimaryEntityId);
                OrganizationResponse response =

                    ctx.SystemService.Execute(request);

                ctx.Tracing.Trace(
                    "IssueVoucher result: Success={0}, Message={1}",
                    response["thsn_Success"],
                    response["thsn_Message"]);
            }
            catch (Exception ex)
            {
                // Record the complete error in Plugin Trace Logs.
                ctx.Tracing.Trace(
                    "IssueOnApprovedPlugin failed for Complaint {0}. Error: {1}",
                    ctx.Context.PrimaryEntityId,
                    ex.ToString());

                // Mark the asynchronous execution as failed.
                // The Complaint approval remains saved.
                // V8 can retry issuance while the Voucher is Pending Approval.
                throw new InvalidPluginExecutionException(
                    "Automatic voucher issuance failed. " +
                    "Check the System Job and Plugin Trace Logs. " +
                    "The Voucher Issuance Retry flow can retry the operation.",
                    ex);
            }
            ctx.Tracing.Trace("IssueOnApprovedPlugin finished.");
        }
    }
}
