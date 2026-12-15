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

        // Custom API request parameter names
        private const string VoucherIdParameter = "VoucherId2";
        private const string JustificationParameter = "Justification";

        protected override void Run(PluginContext ctx)
        {
            try
            {
                ctx.Tracing.Trace(
                    "CancelVoucherPlugin V2 started.");

                // Step 1: Verify Custom API message
                if (ctx.Context.MessageName != "thsn_CancelVoucherV2")
                {
                    ctx.Tracing.Trace(
                        "Different message. Plugin skipped.");

                    return;
                }

                // Step 2: Check VoucherId2 parameter
                if (!ctx.Context.InputParameters.Contains(
                    VoucherIdParameter))
                {
                    throw new InvalidPluginExecutionException(
                        "VoucherId2 is required.");
                }

                // Get Voucher ID
                object voucherParameter =
                    ctx.Context.InputParameters[VoucherIdParameter];

                // Validate GUID type
                if (!(voucherParameter is Guid))
                {
                    throw new InvalidPluginExecutionException(
                        "VoucherId2 must be a valid GUID.");
                }

                Guid voucherId = (Guid)voucherParameter;

                // Check empty GUID
                if (voucherId == Guid.Empty)
                {
                    throw new InvalidPluginExecutionException(
                        "VoucherId2 cannot be empty.");
                }

                ctx.Tracing.Trace(
                    "VoucherId2 validated successfully.");

                // Step 3: Get cancellation justification
                string justification = "";

                if (ctx.Context.InputParameters.Contains(
                    JustificationParameter))
                {
                    justification =
                        ctx.Context.InputParameters[
                            JustificationParameter]?.ToString();
                }

                // Validate justification
                if (string.IsNullOrWhiteSpace(justification))
                {
                    throw new InvalidPluginExecutionException(
                        "Cancellation justification is required.");
                }

                justification = justification.Trim();

                ctx.Tracing.Trace(
                    "Cancellation justification validated.");

                // Step 4: Retrieve Voucher record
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
                        "Voucher record not found.");
                }

                ctx.Tracing.Trace(
                    "Voucher record retrieved successfully.");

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

                ctx.Tracing.Trace(
                    "Voucher status is Issued.");

                // Step 6: Get linked Complaint
                EntityReference complaintRef =
                    voucher.GetAttributeValue<EntityReference>(
                        "thsn_linkedcomplaint");

                if (complaintRef == null ||
                    complaintRef.Id == Guid.Empty)
                {
                    throw new InvalidPluginExecutionException(
                        "Voucher has no linked Complaint.");
                }

                ctx.Tracing.Trace(
                    "Linked Complaint found.");

                // Step 7: Update Voucher
                Entity updateVoucher =
                    new Entity(VoucherTable, voucherId);

                // Set status to Cancelled
                updateVoucher["statuscode"] =
                    new OptionSetValue(CancelledStatus);

                // Record who cancelled the Voucher
                updateVoucher["thsn_cancelledby"] =
                    new EntityReference(
                        "systemuser",
                        ctx.Context.InitiatingUserId);

                // Record cancellation date
                updateVoucher["thsn_cancelledon"] =
                    DateTime.UtcNow;

                // Save cancellation justification
                updateVoucher["thsn_cancellationjustification"] =
                    justification;

                ctx.SystemService.Update(updateVoucher);

                ctx.Tracing.Trace(
                    "Voucher updated to Cancelled.");

                // Step 8: Create Complaint Event
                EventWriter.WriteEvent(
                    ctx.SystemService,
                    complaintRef,
                    new OptionSetValue(
                        VoucherCancelledEventType),
                    new EntityReference(
                        "systemuser",
                        ctx.Context.InitiatingUserId),
                    comments: justification,
                    voucherRef: new EntityReference(
                        VoucherTable,
                        voucherId)
                );

                ctx.Tracing.Trace(
                    "Voucher cancellation Complaint Event created.");

                // Step 9: Set Custom API response
                ctx.Context.OutputParameters["Success"] = true;

                ctx.Context.OutputParameters["Message"] =
                    "Voucher cancelled successfully.";

                // Return Voucher Number
                ctx.Context.OutputParameters["VoucherId"] =
                    voucher.GetAttributeValue<string>(
                        "thsn_vouchernumber") ?? "";

                ctx.Tracing.Trace(
                    "CancelVoucherPlugin V2 completed successfully.");
            }
            catch (InvalidPluginExecutionException)
            {
                // Keep business validation errors unchanged
                throw;
            }
            catch (Exception ex)
            {
                // Trace unexpected errors
                ctx.Tracing.Trace(
                    "Unexpected error in CancelVoucherPlugin: " +
                    ex.ToString());

                throw new InvalidPluginExecutionException(
                    "An unexpected error occurred while cancelling the voucher.");
            }
        }
    }
}