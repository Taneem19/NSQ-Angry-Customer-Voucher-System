using AngryCustomerVoucherRecoveryPlugins.Shared;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using Thsn.Plugins.Common;

namespace THSN.AngryCustomerRecoveryVoucherSystem.Plugins
{
    public class ApprovedToClosedEventPlugin : PluginBase
    {
        // Complaint Status Reasons
        private const int Approved = 642870004;
        private const int Closed = 642870010;

        // Complaint Event Type
        private const int ClosedEventType = 642870007;

        // Complaint Event Status Mapping
        private const int EventApproved = 642870003;
        private const int EventClosed = 642870004;

        // Entity Names
        private const string ComplaintEntity = "thsn_complaints";
        private const string VoucherEntity = "thsn_voucher";

        // Voucher Lookup
        private const string VoucherComplaintLookup =
            "thsn_linkedcomplaint";

        protected override void Run(PluginContext ctx)
        {
            ITracingService tracing = ctx.Tracing;

            tracing.Trace(
                "ApprovedToClosedEventPlugin execution started.");

            if (ctx.Context.MessageName != "Update" ||
                ctx.Context.PrimaryEntityName != ComplaintEntity)
            {
                return;
            }

            Entity target = ctx.Target;

            if (target == null ||
                !target.Contains("statuscode"))
            {
                return;
            }

            if (!ctx.Context.PreEntityImages.Contains("PreImage"))
            {
                throw new InvalidPluginExecutionException(
                    "PreImage is required for ApprovedToClosedEventPlugin.");
            }

            Entity preImage =
                ctx.Context.PreEntityImages["PreImage"];

            OptionSetValue oldStatus =
                preImage.GetAttributeValue<OptionSetValue>(
                    "statuscode");

            OptionSetValue newStatus =
                target.GetAttributeValue<OptionSetValue>(
                    "statuscode");

            if (oldStatus == null || newStatus == null)
            {
                return;
            }

            tracing.Trace(
                $"Old Status: {oldStatus.Value}, New Status: {newStatus.Value}");

            // Only Approved -> Closed
            if (oldStatus.Value != Approved ||
                newStatus.Value != Closed)
            {
                return;
            }

            tracing.Trace(
                "Approved to Closed transition detected.");

            // ==========================================
            // FIND ACTIVE VOUCHER
            // ==========================================

            QueryExpression query =
                new QueryExpression(VoucherEntity)
                {
                    ColumnSet = new ColumnSet(false),
                    TopCount = 2
                };

            query.Criteria.AddCondition(
                VoucherComplaintLookup,
                ConditionOperator.Equal,
                target.Id);

            query.Criteria.AddCondition(
                "statecode",
                ConditionOperator.Equal,
                0);

            EntityCollection vouchers =
                ctx.Service.RetrieveMultiple(query);

            if (vouchers.Entities.Count == 0)
            {
                throw new InvalidPluginExecutionException(
                    "No Active voucher found for this complaint.");
            }

            if (vouchers.Entities.Count > 1)
            {
                throw new InvalidPluginExecutionException(
                    "Multiple Active vouchers found for this complaint.");
            }

            EntityReference voucherRef =
                vouchers.Entities[0].ToEntityReference();

            tracing.Trace(
                $"Active Voucher Found: {voucherRef.Id}");

            // ==========================================
            // CREATE COMPLAINT EVENT
            // ==========================================

            EventWriter.WriteEvent(
                ctx.SystemService,
                new EntityReference(
                    ComplaintEntity,
                    target.Id),
                new OptionSetValue(ClosedEventType),
                new EntityReference(
                    "systemuser",
                    ctx.Context.InitiatingUserId),
                new OptionSetValue(EventApproved),
                new OptionSetValue(EventClosed),
                "Complaint closed by Executive after approval.",
                voucherRef
            );

            tracing.Trace(
                "Closed Complaint Event created successfully.");
        }
    }
}