using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using Thsn.Plugins.Common;
using AngryCustomerVoucherRecoveryPlugins.Shared;

namespace AngryCustomerVoucherRecoveryPlugins.Voucher
{
    public class CancelVoucherPlugin : PluginBase
    {
        private const string VoucherTable = "thsn_voucher";
        private const int IssuedStatus = 642870001;
        private const int CancelledStatus = 2;
        private const int VoucherCancelledEventType = 642870005;

        protected override void Run(PluginContext ctx)
        {
            try
            {
                ctx.Tracing.Trace("CancelVoucherPlugin started.");

                // Step 1: Validate request parameters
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

                string justification = "";

                if (ctx.Context.InputParameters.Contains("Justification"))
                {
                    justification =
                        ctx.Context.InputParameters["Justification"]
                        ?.ToString();
                }

                // Step 2: Validate justification
                if (string.IsNullOrWhiteSpace(justification))
                {
                    throw new InvalidPluginExecutionException(
                        "Cancellation justification is required.");
                }

                justification = justification.Trim();

                // Step 3: Retrieve the exact voucher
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

                ctx.Tracing.Trace("Voucher retrieved successfully.");

                // Step 4: Check voucher status
                OptionSetValue status =
                    voucher.GetAttributeValue<OptionSetValue>(
                        "statuscode");

                if (status == null || status.Value != IssuedStatus)
                {
                    throw new InvalidPluginExecutionException(
                        "Only Issued vouchers can be cancelled.");
                }

                // Step 5: Get linked complaint
                EntityReference complaintRef =
                    voucher.GetAttributeValue<EntityReference>(
                        "thsn_linkedcomplaint");

                if (complaintRef == null)
                {
                    throw new InvalidPluginExecutionException(
                        "Voucher has no linked complaint.");
                }

                ctx.Tracing.Trace("Voucher validation passed.");

                // Step 6: Update voucher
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

                ctx.Tracing.Trace("Voucher cancellation updated.");

                // Step 7: Create Complaint Event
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

                // Step 8: Return response
                ctx.Context.OutputParameters["Success"] = true;

                ctx.Context.OutputParameters["Message"] =
                    "Voucher cancelled successfully.";

                ctx.Context.OutputParameters["VoucherId"] =
                    voucher.GetAttributeValue<string>(
                        "thsn_vouchernumber");

                ctx.Tracing.Trace("CancelVoucherPlugin completed.");
            }
            catch (InvalidPluginExecutionException)
            {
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