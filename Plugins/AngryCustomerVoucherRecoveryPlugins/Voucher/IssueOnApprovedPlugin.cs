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
                    new EntityReference("thsn_complaint", ctx.Context.PrimaryEntityId);
                OrganizationResponse response =

                    ctx.SystemService.Execute(request);

                ctx.Tracing.Trace(
                    "IssueVoucher result: Success={0}, Message={1}",
                    response["thsn_Success"],
                    response["thsn_Message"]);
            }
            catch (Exception ex)
            {
                // The complaint must stay Approved, so the error is only logged.
                ctx.Tracing.Trace(
                    "Voucher issuance failed. V8 will retry. Reason: {0}",
                    ex.Message);

            }
            ctx.Tracing.Trace("IssueOnApprovedPlugin finished.");
        }
    }
}
