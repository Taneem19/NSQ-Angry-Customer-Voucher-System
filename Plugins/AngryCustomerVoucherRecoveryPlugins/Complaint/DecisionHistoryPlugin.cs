using AngryCustomerVoucherRecoveryPlugins.Shared;
using AngryCustomerVoucherRecoveryPlugins.Voucher;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using System.Collections.Generic;
using Thsn.Plugins.Common;

namespace THSN.AngryCustomerRecoveryVoucherSystem.Plugins
{
    public class DecisionHistoryPlugin : PluginBase
    {
        // ==========================================
        // COMPLAINT STATUS REASONS
        // ==========================================

        private const int UnderReview = 642870002;
        private const int InfoRequested = 642870003;
        private const int Rejected = 642870008;
        private const int Closed = 642870010;
        private const int Approved = 642870004;


        // ==========================================
        // SUPERVISOR DECISIONS
        // ==========================================

        private const int RejectDecision = 1100;
        private const int SendBackDecision = 1110;
        private const int ApproveDecision = 1000;

        // ==========================================
        // CLOSURE REASONS
        // ==========================================

        private const int VoucherRejectedReason = 2100;
        private const int SupersededReason = 2400;

        // ==========================================
        // VOUCHER STATUS REASONS
        // ==========================================

        private const int VoucherPendingApproval = 1;
        private const int VoucherRejected = 642870002;

        // ======================
        // COMPLAINT EVENT TYPES
        // ======================

        private const int RejectedEventType = 642870002;
        private const int SentBackEventType = 642870003;
        private const int ClosedEventType = 642870007;
        private const int ApprovedEventType = 642870001;

        // ==========================================
        // ENTITY AND ATTRIBUTE SCHEMA NAMES
        // ==========================================

        private const string ComplaintEntity = "thsn_complaints";

        // TODO: Confirm actual Voucher entity logical name.
        private const string VoucherEntity = "thsn_voucher";

        // TODO: Confirm actual Complaint lookup on Voucher.
        private const string VoucherComplaintLookup = "thsn_linkedcomplaint";

        // ==========================================
        // MAIN EXECUTION
        // ==========================================

        protected override void Run(PluginContext ctx)
        {
            Entity target = ctx.Target;

            if (target == null)
            {
                return;
            }

            if (ctx.Context.MessageName != "Update" ||
                ctx.Context.PrimaryEntityName != ComplaintEntity)
            {
                return;
            }

            if (!ctx.Context.PreEntityImages.Contains("PreImage"))
            {
                throw new InvalidPluginExecutionException(
                    "PreImage is required for DecisionHistoryPlugin.");
            }
            ITracingService tracing = ctx.Tracing;
            tracing.Trace("trace started");
            Entity preImage =
                ctx.Context.PreEntityImages["PreImage"];

            int oldStatus = GetChoice(
                preImage,
                "statuscode");

            int requestedStatus = target.Contains("statuscode")
                ? GetChoice(target, "statuscode")
                : oldStatus;

            // ==========================================
            // C12: INDEPENDENT CLOSURE VALIDATION
            // ==========================================

            if (requestedStatus == Closed &&
                oldStatus != Closed)
            {
                int closureReason = target.Contains("thsn_closurereason")
                    ? GetChoice(target, "thsn_closurereason")
                    : GetChoice(preImage, "thsn_closurereason");

                if (closureReason == 0)
                {
                    throw new InvalidPluginExecutionException(
                        "Closure Reason is mandatory when closing a complaint.");
                }
            }

            // No Supervisor decision supplied.
            if (!target.Contains("thsn_decision"))
            {
                return;
            }

            int newDecision = GetChoice(
                target,
                "thsn_decision");


            if (newDecision != ApproveDecision &&
                newDecision != RejectDecision &&
                newDecision != SendBackDecision)
            {
                return;
            }

            // ==========================================
            // VALIDATE CURRENT COMPLAINT STATUS
            // ==========================================

            if (oldStatus != UnderReview)
            {
                throw new InvalidPluginExecutionException(
                    "Supervisor decisions are only allowed when the complaint is Under Review.");
            }

            // ==========================================
            // C11: VALIDATE DECISION COMMENTS
            // ==========================================

            string comments = target.Contains("thsn_decisioncomments")
                ? target.GetAttributeValue<string>(
                    "thsn_decisioncomments")
                : null;

            if (newDecision != ApproveDecision &&
                string.IsNullOrWhiteSpace(comments))
            {
                throw new InvalidPluginExecutionException(
                    "New Decision Comments are mandatory for Reject and Send Back.");
            }
            // ==========================================
            // POPULATE DECISION DETAILS
            // ==========================================

            target["thsn_decidedby"] = new EntityReference(
                "systemuser",
                ctx.Context.InitiatingUserId);

            target["thsn_decidedon"] = DateTime.UtcNow;
            // ==========================================
            // PROCESS SUPERVISOR DECISION
            // ==========================================

            if (newDecision == ApproveDecision)
            {
                ProcessApprove(
                    ctx,
                    target,
                    comments);
            }
            else if (newDecision == SendBackDecision)
            {
                ProcessSendBack(
                    ctx,
                    target,
                    comments);
            }
            else
            {
                ProcessReject(
                    ctx,
                    target,
                    comments);
            }
        }

        // ==========================================
        // APPROVE COMPLAINT
        // ==========================================

        private void ProcessApprove(
            PluginContext ctx,
            Entity target,
            string comments)
        {
            // C21: Validate existing lower-severity Issued vouchers.
            ApprovalGuard.Check(
                ctx.Service,
                ctx.Tracing,
                target.Id);

            // Find the Pending Approval voucher.
            Entity voucher = GetPendingApprovalVoucher(
                ctx,
                target.Id);

            // Update approval details on Voucher.
            Entity updateVoucher = new Entity(
                VoucherEntity,
                voucher.Id);

            updateVoucher["thsn_approvedby"] =
                new EntityReference(
                    "systemuser",
                    ctx.Context.InitiatingUserId);

            updateVoucher["thsn_approvaldate"] =
                DateTime.UtcNow;

            updateVoucher["thsn_approvalcomments"] =
                comments;

            ctx.Service.Update(updateVoucher);

            // Under Review -> Approved
            target["statuscode"] =
                new OptionSetValue(Approved);

            // Create Approved Complaint Event.
            WriteHistory(
             ctx,
             target.Id,
             ApprovedEventType,
             UnderReview,
             Approved,
             comments,
             voucher.ToEntityReference());
        }

        // ==========================================
        // GET PENDING APPROVAL VOUCHER
        // ==========================================

        private Entity GetPendingApprovalVoucher(
            PluginContext ctx,
            Guid complaintId)
        {   
            QueryExpression query =
                new QueryExpression(VoucherEntity)
                {
                    ColumnSet = new ColumnSet("statuscode"),
                    TopCount = 2
                };

            query.Criteria.AddCondition(
                VoucherComplaintLookup,
                ConditionOperator.Equal,
                complaintId);

            query.Criteria.AddCondition(
                "statuscode",
                ConditionOperator.Equal,
                VoucherPendingApproval);

            EntityCollection vouchers =
                ctx.Service.RetrieveMultiple(query);

            if (vouchers.Entities.Count == 0)
            {
                throw new InvalidPluginExecutionException(
                    "No Pending Approval voucher exists for this complaint.");
            }

            if (vouchers.Entities.Count > 1)
            {
                throw new InvalidPluginExecutionException(
                    "Multiple Pending Approval vouchers found for this complaint.");
            }

            return vouchers.Entities[0];
        }

        // ==========================================
        // SEND BACK
        // ==========================================
        private EntityReference GetOptionalVoucher(
    PluginContext ctx,
    Guid complaintId)
        {
            QueryExpression query =
                new QueryExpression(VoucherEntity)
                {
                    ColumnSet = new ColumnSet(false),
                    TopCount = 1
                };

            query.Criteria.AddCondition(
                VoucherComplaintLookup,
                ConditionOperator.Equal,
                complaintId);

            query.Criteria.AddCondition(
                "statuscode",
                ConditionOperator.Equal,
                VoucherPendingApproval);

            EntityCollection vouchers =
                ctx.Service.RetrieveMultiple(query);

            return vouchers.Entities.Count > 0
                ? vouchers.Entities[0].ToEntityReference()
                : null;
        }
        private void ProcessSendBack(
    PluginContext ctx,
    Entity target,
    string comments)
        {
            // Find associated voucher, if available.
            EntityReference voucherRef =
                GetOptionalVoucher(ctx, target.Id);

            // Under Review -> Info Requested
            target["statuscode"] =
                new OptionSetValue(InfoRequested);

            WriteHistory(
                ctx,
                target.Id,
                SentBackEventType,
                UnderReview,
                InfoRequested,
                comments,
                voucherRef);
        }

        // ==========================================
        // C20 + C23: REJECT AND CLOSE
        // ==========================================

        private void ProcessReject(
            PluginContext ctx,
            Entity target,
            string comments)
        {
            int selectedReason = target.Contains("thsn_closurereason")
                ? GetChoice(target, "thsn_closurereason")
                : 0;

            // Only Superseded may be pre-selected.
            if (selectedReason != 0 &&
                selectedReason != SupersededReason)
            {
                throw new InvalidPluginExecutionException(
                    "Only Superseded by More Severe Incident may be pre-selected when rejecting.");
            }

            int finalReason =
                selectedReason == SupersededReason
                    ? SupersededReason
                    : VoucherRejectedReason;

            // Reject the associated Pending Approval voucher.
            EntityReference voucherRef =
                RejectPendingVoucher(ctx, target.Id);

            // Final Complaint status.
            target["statecode"] =
                new OptionSetValue(1);

            target["statuscode"] =
                new OptionSetValue(Closed);

            target["thsn_closurereason"] =
                new OptionSetValue(finalReason);

            // Logical transition:
            // Under Review -> Rejected
            WriteHistory(
                ctx,
                target.Id,
                RejectedEventType,
                UnderReview,
                Rejected,
                comments);

            // Logical transition:
            // Rejected -> Closed
            WriteHistory(
                ctx,
                target.Id,
                ClosedEventType,
                Rejected,
                Closed,
                "Complaint closed after Supervisor rejection.");
        }

        // ==========================================
        // REJECT PENDING APPROVAL VOUCHER
        // ==========================================

        private EntityReference RejectPendingVoucher(
            PluginContext ctx,
            Guid complaintId)
        {
            QueryExpression query =
                new QueryExpression(VoucherEntity)
                {
                    ColumnSet = new ColumnSet(
                        "statuscode",
                        "statecode")
                };

            query.Criteria.AddCondition(
                VoucherComplaintLookup,
                ConditionOperator.Equal,
                complaintId);

            query.Criteria.AddCondition(
                "statuscode",
                ConditionOperator.Equal,
                VoucherPendingApproval);

            EntityCollection vouchers =
                ctx.Service.RetrieveMultiple(query);

            foreach (Entity voucher in vouchers.Entities)
            {
                Entity updateVoucher =
                    new Entity(
                        VoucherEntity,
                        voucher.Id);

                updateVoucher["statecode"] =
                    new OptionSetValue(1);

                updateVoucher["statuscode"] =
                    new OptionSetValue(VoucherRejected);

                ctx.Service.Update(updateVoucher);
            }

            return vouchers.Entities.Count > 0
                ? vouchers.Entities[0].ToEntityReference()
                : null;
        }

        // ==========================================
        // COMPLAINT EVENT HISTORY
        // ==========================================
        private void WriteHistory(
            PluginContext ctx,
            Guid complaintId,
            int eventType,
            int fromStatus,
            int toStatus,
            string comments,
            EntityReference voucherRef = null)
        {
            if (eventType < 0)
            {
                throw new InvalidPluginExecutionException(
                    "Configure the Closed Event Type value.");
            }

            // Map Complaint statuscode -> Complaint Event status
            var statusMap = new Dictionary<int, int>
    {
        { 1, 642870005 },         // Draft
        { 642870001, 642870000 }, // Submitted
        { 642870002, 642870001 }, // Under Review
        { 642870003, 642870007 }, // Info Requested
        { 642870004, 642870003 }, // Approved
        { 642870008, 642870006 }, // Rejected
        { 642870010, 642870004 }  // Closed
    };

            // Map From Status
            if (!statusMap.TryGetValue(fromStatus, out int mappedFrom))
            {
                throw new InvalidPluginExecutionException(
                    $"Invalid Complaint From Status: {fromStatus}");
            }

            // Map To Status
            if (!statusMap.TryGetValue(toStatus, out int mappedTo))
            {
                throw new InvalidPluginExecutionException(
                    $"Invalid Complaint To Status: {toStatus}");
            }

            EventWriter.WriteEvent(
                ctx.SystemService,
                new EntityReference(ComplaintEntity, complaintId),
                new OptionSetValue(eventType),
                new EntityReference(
                    "systemuser",
                    ctx.Context.InitiatingUserId),
                new OptionSetValue(mappedFrom),
                new OptionSetValue(mappedTo),
                comments,
                voucherRef);
        }

        // ==========================================
        // HELPER: READ CHOICE VALUE
        // ==========================================

        private int GetChoice(
            Entity entity,
            string attributeName)
        {
            if (entity == null)
            {
                return 0;
            }

            OptionSetValue value =
                entity.GetAttributeValue<OptionSetValue>(
                    attributeName);

            return value == null
                ? 0
                : value.Value;
        }
    }
}