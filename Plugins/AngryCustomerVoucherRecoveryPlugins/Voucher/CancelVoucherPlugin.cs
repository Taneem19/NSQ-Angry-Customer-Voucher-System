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

        // Voucher state values
        private const int ActiveState = 0;
        private const int InactiveState = 1;

        // Voucher status reason values
        private const int IssuedStatus = 642870001;
        private const int CancelledStatus = 2;

        // Complaint Event Type: Voucher Cancelled
        private const int VoucherCancelledEventType = 642870005;

        // Custom API name and request parameters
        private const string ApiName = "thsn_CancelVoucherV2";
        private const string VoucherIdParameter = "VoucherId2";
        private const string JustificationParameter = "Justification";

        protected override void Run(PluginContext ctx)
        {
            try
            {
                ctx.Tracing.Trace(
                    "CancelVoucherPlugin V2 started.");

                // Step 1: Verify Custom API message
                if (ctx.Context.MessageName != ApiName)
                {
                    ctx.Tracing.Trace(
                        "Different API message. Plugin skipped.");

                    return;
                }

                // Step 2: Validate VoucherId2
                if (!ctx.Context.InputParameters.Contains(
                    VoucherIdParameter))
                {
                    throw new InvalidPluginExecutionException(
                        "VoucherId2 is required.");
                }

                object voucherParameter =
                    ctx.Context.InputParameters[VoucherIdParameter];

                if (!(voucherParameter is Guid))
                {
                    throw new InvalidPluginExecutionException(
                        "VoucherId2 must be a valid GUID.");
                }

                Guid voucherId = (Guid)voucherParameter;

                if (voucherId == Guid.Empty)
                {
                    throw new InvalidPluginExecutionException(
                        "VoucherId2 cannot be empty.");
                }

                ctx.Tracing.Trace(
                    "VoucherId2 validated successfully.");

                // Step 3: Validate cancellation justification
                string justification = "";

                if (ctx.Context.InputParameters.Contains(
                    JustificationParameter))
                {
                    justification =
                        ctx.Context.InputParameters[
                            JustificationParameter]?.ToString();
                }

                if (string.IsNullOrWhiteSpace(justification))
                {
                    throw new InvalidPluginExecutionException(
                        "Cancellation justification is required.");
                }

                justification = justification.Trim();

                ctx.Tracing.Trace(
                    "Cancellation justification validated.");

                // Step 4: Retrieve Voucher
                Entity voucher = ctx.SystemService.Retrieve(
                    VoucherTable,
                    voucherId,
                    new ColumnSet(
                        "statecode",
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
                    "Voucher retrieved successfully.");

                // Step 5: Check Voucher state and status
                OptionSetValue state =
                    voucher.GetAttributeValue<OptionSetValue>(
                        "statecode");

                OptionSetValue status =
                    voucher.GetAttributeValue<OptionSetValue>(
                        "statuscode");

                // Voucher must be Active and Issued
                if (state == null ||
                    state.Value != ActiveState ||
                    status == null ||
                    status.Value != IssuedStatus)
                {
                    throw new InvalidPluginExecutionException(
                        "Only Issued vouchers can be cancelled.");
                }

                ctx.Tracing.Trace(
                    "Voucher is Active and Issued.");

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

                if (complaintRef.LogicalName != "thsn_complaint")
                {
                    throw new InvalidPluginExecutionException(
                        "Voucher has an invalid Complaint reference.");
                }

                ctx.Tracing.Trace(
                    "Linked Complaint validated.");

                // Step 7: Prepare Voucher update
                Entity updateVoucher =
                    new Entity(VoucherTable, voucherId);

                // IMPORTANT FIX:
                // Cancelled belongs to the Inactive state.

                // Change Voucher state to Inactive
                updateVoucher["statecode"] =
                    new OptionSetValue(InactiveState);

                // Change Status Reason to Cancelled
                updateVoucher["statuscode"] =
                    new OptionSetValue(CancelledStatus);

                // Record the user who cancelled the Voucher
                updateVoucher["thsn_cancelledby"] =
                    new EntityReference(
                        "systemuser",
                        ctx.Context.InitiatingUserId);

                // Record cancellation date and time
                updateVoucher["thsn_cancelledon"] =
                    DateTime.UtcNow;

                // Save cancellation justification
                updateVoucher["thsn_cancellationjustification"] =
                    justification;

                // Step 8: Update Voucher
                ctx.SystemService.Update(updateVoucher);

                ctx.Tracing.Trace(
                    "Voucher state changed to Inactive.");

                ctx.Tracing.Trace(
                    "Voucher status changed to Cancelled.");

                // Step 9: Create Complaint Event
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

                // Step 10: Set Custom API response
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
                // Preserve business validation messages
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