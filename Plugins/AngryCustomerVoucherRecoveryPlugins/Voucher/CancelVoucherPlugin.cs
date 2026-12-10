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
                ctx.Tracing.Trace(
                    "CancelVoucherPlugin started.");

                // Request Parameters
                Guid complaintId =
                    (Guid)ctx.Context.InputParameters["ComplaintId"];

                string justification =
                    ctx.Context.InputParameters["Justification"]
                    ?.ToString();

                // Validate Justification
                if (string.IsNullOrWhiteSpace(justification))
                {
                    throw new InvalidPluginExecutionException(
                        "Cancellation justification is required.");
                }

                // Find Voucher linked to Complaint
                QueryExpression query =
                    new QueryExpression(VoucherTable);

                query.ColumnSet = new ColumnSet(
                    "statuscode",
                    "thsn_vouchernumber",
                    "thsn_linkedcomplaint");

                query.Criteria.AddCondition(
                    "thsn_linkedcomplaint",
                    ConditionOperator.Equal,
                    complaintId);

                EntityCollection vouchers =
                    ctx.SystemService.RetrieveMultiple(query);

                if (vouchers.Entities.Count == 0)
                {
                    throw new InvalidPluginExecutionException(
                        "No voucher found for the complaint.");
                }

                Entity voucher =
                    vouchers.Entities[0];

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
                    "Issued voucher found.");

                // Cancel Voucher
                Entity updateVoucher =
                    new Entity(
                        VoucherTable,
                        voucher.Id);

                updateVoucher["statuscode"] =
                    new OptionSetValue(
                        CancelledStatus);

                updateVoucher["thsn_cancelledby"] =
                    new EntityReference(
                        "systemuser",
                        ctx.Context.InitiatingUserId);

                updateVoucher["thsn_cancelledon"] =
                    DateTime.UtcNow;

                updateVoucher[
                    "thsn_cancellationjustification"] =
                    justification;

                ctx.SystemService.Update(
                    updateVoucher);

                ctx.Tracing.Trace(
                    "Voucher cancelled successfully.");

                // Create Complaint Event
                EventWriter.WriteEvent(
                    ctx.SystemService,
                    new EntityReference(
                        "thsn_complaint",
                        complaintId),
                    new OptionSetValue(
                        VoucherCancelledEventType),
                    new EntityReference(
                        "systemuser",
                        ctx.Context.InitiatingUserId),
                    comments: justification,
                    voucherRef:
                        new EntityReference(
                            VoucherTable,
                            voucher.Id));

                ctx.Tracing.Trace(
                    "Complaint Event created.");

                // Response Parameters
                ctx.Context.OutputParameters["Success"] =
                    true;

                ctx.Context.OutputParameters["Message"] =
                    "Voucher cancelled successfully.";

                ctx.Context.OutputParameters["VoucherId"] =
                    voucher.GetAttributeValue<string>(
                        "thsn_vouchernumber");

                ctx.Tracing.Trace(
                    "CancelVoucherPlugin completed.");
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
                    "An unexpected error occurred while cancelling the voucher.");
            }
        }
    }
}