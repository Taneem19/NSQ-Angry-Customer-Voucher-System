using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using Thsn.Plugins.Common;
using AngryCustomerVoucherRecoveryPlugins.Shared;
 
namespace AngryCustomerVoucherRecoveryPlugins.Voucher
{
    public class CancelVoucherPlugin : PluginBase
    {
        // Table logical name
        private const string VoucherTable = "thsn_voucher";
 
        // Voucher status values
        private const int IssuedStatus = 642870001;
        private const int CancelledStatus = 2;
 
        // Complaint Event Type: Voucher Cancelled
        private const int VoucherCancelledEventType = 642870005;
 
        protected override void Run(PluginContext ctx)
        {
            try
            {
                ctx.Tracing.Trace("CancelVoucherPlugin started.");
 
                // Step 1: Verify Custom API
                if (ctx.Context.MessageName != "thsn_CancelVoucherV2")
                {
                    ctx.Tracing.Trace("Different message. Skipping.");
                    return;
                }
 
                // Step 2: Validate VoucherId parameter
                if (!ctx.Context.InputParameters.Contains("VoucherId"))
                {
                    throw new InvalidPluginExecutionException(
                        "VoucherId is required.");
                }
 
                object voucherParameter =
                    ctx.Context.InputParameters["VoucherId"];
 
                if (!(voucherParameter is Guid))
                {
                    throw new InvalidPluginExecutionException(
                        "VoucherId must be a valid GUID.");
                }
 
                Guid voucherId = (Guid)voucherParameter;
 
                if (voucherId == Guid.Empty)
                {
                    throw new InvalidPluginExecutionException(
                        "VoucherId cannot be empty.");
                }
 
                ctx.Tracing.Trace("VoucherId validated.");
 
                // Step 3: Validate Justification
                string justification = "";
 
                if (ctx.Context.InputParameters.Contains("Justification"))
                {
                    justification =
                        ctx.Context.InputParameters["Justification"]
                        ?.ToString();
                }
 
                if (string.IsNullOrWhiteSpace(justification))
                {
                    throw new InvalidPluginExecutionException(
                        "Cancellation justification is required.");
                }
 
                justification = justification.Trim();
 
                ctx.Tracing.Trace("Justification validated.");
 
                // Step 4: Retrieve Voucher
                Entity voucher = ctx.SystemService.Retrieve(
                    VoucherTable,
                    voucherId,
                    new ColumnSet(
                        "statuscode",
                        "thsn_vouchernumber",
                        "thsn_linkedcomplaint"
                    )
                );
 
                if (voucher == null)
                {
                    throw new InvalidPluginExecutionException(
                        "Voucher not found.");
                }
 
                ctx.Tracing.Trace("Voucher retrieved.");
 
                // Step 5: Check Voucher status
                OptionSetValue status =
                    voucher.GetAttributeValue<OptionSetValue>(
                        "statuscode");
 
                if (status == null ||
                    status.Value != IssuedStatus)
                {
                    throw new InvalidPluginExecutionException(
                        "Only Issued vouchers can be cancelled.");
                }
 
                ctx.Tracing.Trace("Voucher is Issued.");
 
                // Step 6: Get linked Complaint
                EntityReference complaintRef =
                    voucher.GetAttributeValue<EntityReference>(
                        "thsn_linkedcomplaint");
 
                if (complaintRef == null)
                {
                    throw new InvalidPluginExecutionException(
                        "Voucher has no linked Complaint.");
                }
 
                // Step 7: Update Voucher
                Entity updateVoucher =
                    new Entity(VoucherTable, voucherId);
 
                updateVoucher["statuscode"] =
                    new OptionSetValue(CancelledStatus);
 
                updateVoucher["thsn_cancelledby"] =
                    new EntityReference(
                        "systemuser",
                        ctx.Context.InitiatingUserId);
 
                updateVoucher["thsn_cancelledon"] =
                    DateTime.UtcNow;
 
                updateVoucher["thsn_cancellationjustification"] =
                    justification;
 
                ctx.SystemService.Update(updateVoucher);
 
                ctx.Tracing.Trace("Voucher cancelled.");
 
                // Step 8: Create Complaint Event
                EventWriter.WriteEvent(
                    ctx.SystemService,
                    complaintRef,
                    new OptionSetValue(VoucherCancelledEventType),
                    new EntityReference(
                        "systemuser",
                        ctx.Context.InitiatingUserId),
                    comments: justification,
                    voucherRef: new EntityReference(
                        VoucherTable,
                        voucherId)
                );
 
                ctx.Tracing.Trace("Complaint Event created.");
 
                // Step 9: Return response
                ctx.Context.OutputParameters["Success"] = true;
 
                ctx.Context.OutputParameters["Message"] =
                    "Voucher cancelled successfully.";
 
                ctx.Context.OutputParameters["VoucherId"] =
                    voucher.GetAttributeValue<string>(
                        "thsn_vouchernumber");
 
                ctx.Tracing.Trace(
                    "CancelVoucherPlugin completed successfully.");
            }
            catch (InvalidPluginExecutionException)
            {
                // Preserve business validation messages
                throw;
            }
            catch (Exception ex)
            {
                ctx.Tracing.Trace(
                    "Unexpected error: " + ex.ToString());
 
                throw new InvalidPluginExecutionException(
                    "An unexpected error occurred while cancelling the voucher.");
            }
        }
    }
}