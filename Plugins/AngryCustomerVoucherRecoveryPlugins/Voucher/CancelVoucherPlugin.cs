using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using Thsn.Plugins.Common;
using AngryCustomerVoucherRecoveryPlugins.Shared;

namespace AngryCustomerVoucherRecoveryPlugins.Voucher
{
    public class CancelVoucherPlugin : PluginBase
    {
        // Dataverse table logical names
        private const string VoucherTable = "thsn_voucher";
        private const string ComplaintTable = "thsn_complaints";

        // Voucher state values
        private const int ActiveState = 0;
        private const int InactiveState = 1;

        // Voucher status reason values
        private const int IssuedStatus = 642870001;
        private const int CancelledStatus = 2;

        // Complaint Event Type: Voucher Cancelled
        private const int VoucherCancelledEventType = 642870005;

        // Custom API name
        private const string ApiName = "thsn_CancelVoucherV2";

        // Custom API request parameters
        private const string VoucherIdParameter = "VoucherId2";
        private const string JustificationParameter = "Justification";

        protected override void Run(PluginContext ctx)
        {
            try
            {
                ctx.Tracing.Trace(
                    "CancelVoucherPlugin V2 started.");

                // Step 1: Verify Custom API
                if (ctx.Context.MessageName != ApiName)
                {
                    ctx.Tracing.Trace(
                        "Different API message. Skipping.");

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

                // Step 3: Validate Justification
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

                ctx.Tracing.Trace(
                    "Voucher retrieved successfully.");

                // Step 5: Validate Voucher State and Status
                OptionSetValue state =
                    voucher.GetAttributeValue<OptionSetValue>(
                        "statecode");

                OptionSetValue status =
                    voucher.GetAttributeValue<OptionSetValue>(
                        "statuscode");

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

                // Step 6: Retrieve Linked Complaint
                EntityReference complaintRef =
                    voucher.GetAttributeValue<EntityReference>(
                        "thsn_linkedcomplaint");

                // Trace the actual lookup details
                if (complaintRef == null)
                {
                    ctx.Tracing.Trace(
                        "Linked Complaint reference is NULL.");

                    throw new InvalidPluginExecutionException(
                        "Voucher has no linked Complaint.");
                }

                ctx.Tracing.Trace(
                    "Actual Complaint Logical Name: " +
                    complaintRef.LogicalName);

                ctx.Tracing.Trace(
                    "Linked Complaint ID: " +
                    complaintRef.Id.ToString());

                // Check empty Complaint GUID
                if (complaintRef.Id == Guid.Empty)
                {
                    throw new InvalidPluginExecutionException(
                        "Linked Complaint ID is empty.");
                }

                // Validate lookup table
                if (!string.Equals(
                    complaintRef.LogicalName,
                    ComplaintTable,
                    StringComparison.OrdinalIgnoreCase))
                {
                    ctx.Tracing.Trace(
                        "Complaint lookup table mismatch. Expected: " +
                        ComplaintTable +
                        ", Actual: " +
                        complaintRef.LogicalName);

                    throw new InvalidPluginExecutionException(
                        "Voucher has an invalid Complaint reference.");
                }

                ctx.Tracing.Trace(
                    "Linked Complaint validated.");

                // Step 7: Prepare Voucher Update
                Entity updateVoucher =
                    new Entity(VoucherTable, voucherId);

                // Cancelled belongs to Inactive state
                updateVoucher["statecode"] =
                    new OptionSetValue(InactiveState);

                updateVoucher["statuscode"] =
                    new OptionSetValue(CancelledStatus);

                // Record cancellation user
                updateVoucher["thsn_cancelledby"] =
                    new EntityReference(
                        "systemuser",
                        ctx.Context.InitiatingUserId);

                // Record cancellation date
                updateVoucher["thsn_cancelledon"] =
                    DateTime.UtcNow;

                // Record justification
                updateVoucher["thsn_cancellationjustification"] =
                    justification;

                // Step 8: Update Voucher
                ctx.SystemService.Update(updateVoucher);

                ctx.Tracing.Trace(
                    "Voucher updated to Inactive / Cancelled.");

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

                // Step 10: Set Custom API Response
                ctx.Context.OutputParameters["Success"] = true;

                ctx.Context.OutputParameters["Message"] =
                    "Voucher cancelled successfully.";

                ctx.Context.OutputParameters["VoucherId"] =
                    voucher.GetAttributeValue<string>(
                        "thsn_vouchernumber") ?? "";

                ctx.Tracing.Trace(
                    "CancelVoucherPlugin V2 completed successfully.");
            }
            catch (InvalidPluginExecutionException)
            {
                // Preserve business validation errors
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