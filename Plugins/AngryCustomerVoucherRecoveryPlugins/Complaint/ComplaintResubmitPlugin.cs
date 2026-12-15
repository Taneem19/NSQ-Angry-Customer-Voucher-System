using AngryCustomerVoucherRecoveryPlugins.Shared;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using System.Security.Policy;
using Thsn.Plugins.Common;
using Thsn.Plugins.Shared;

namespace AngryCustomerVoucherRecoveryPlugins.Complaint
{
    public class ComplaintResubmitPlugin : PluginBase
    {
        // Complaint status (statuscode)
        private const int Draft = 1;
        private const int UnderReview = 642870002;
        private const int InfoRequested = 642870003;
        private const int Closed = 642870010;        

        private const int NotEligible = 2200;        

        // Voucher status when rejected 
        private const int VoucherRejected = 642870002;       

        // Event status (thsn_fromstatus / thsn_tostatus)
        private const int EventUnderReview = 642870001;
        private const int EventInfoRequested = 642870007;    
        private const int EventClosed = 642870004;

        // Event type (thsn_eventtype)
        private const int TypeSubmitted = 642870000;
        private const int TypeClosed = 642870007;

        protected override void Run(PluginContext ctx)
        {
            ctx.Tracing.Trace("R1. Started");
            Entity target = ctx.Target;

            if (target == null || !target.Contains("statuscode"))
                return;

            if (!ctx.Context.PreEntityImages.Contains("PreImage"))
                throw new InvalidPluginExecutionException("Pre Image is required.");

            Entity pre = ctx.Context.PreEntityImages["PreImage"];

            int oldStatus = pre.GetAttributeValue<OptionSetValue>("statuscode").Value;
            int newStatus = target.GetAttributeValue<OptionSetValue>("statuscode").Value;

            // Only Info Requested -> Under Review 
            if (oldStatus != InfoRequested || newStatus != UnderReview)
                return;

            ctx.Tracing.Trace("R2. Resubmission");

            // ====================================
            // Read values: Target first, else PreImage
            // ====================================
            EntityReference customer = Get<EntityReference>(target, pre, "thsn_customer");
            string booking = Get<string>(target, pre, "thsn_bookingreference");
            OptionSetValue incident = Get<OptionSetValue>(target, pre, "thsn_incidenttype");
            decimal? delayHours = Get<decimal?>(target, pre, "thsn_delaydurationhours");
            bool? alternate = Get<bool?>(target, pre, "thsn_alternateflightofferedwithin24hours");
            OptionSetValue overridden = Get<OptionSetValue>(target, pre, "thsn_overriddenseverity");

            if (customer == null || incident == null || string.IsNullOrWhiteSpace(booking))
                throw new InvalidPluginExecutionException(
                    "Customer, Incident Type and Booking Reference are required to resubmit.");

            booking = booking.Trim();

            // ====================================
            // C4 / C19 - Duplicate check again
            // ====================================
            Entity duplicate = ComplaintDuplicateCheck.FindOriginal(
                ctx.SystemService,
                pre.LogicalName,
                pre.Id,
                customer.Id,
                booking,
                incident.Value,
                Draft);

            if (duplicate != null)
                throw new InvalidPluginExecutionException(
                    ComplaintDuplicateCheck.Message(duplicate, booking));

            ctx.Tracing.Trace("R3. Duplicate check passed");

            // ====================================
            // C15 - Related complaints linked (if any)
            // ====================================

            ComplaintLinker.Link(ctx.SystemService, pre.LogicalName, pre.Id, customer.Id, booking, ctx.Tracing);
            ctx.Tracing.Trace("4a. Related complaints linked");

            // ====================================
            // C5 - Severity again
            // ====================================
            ConfigReader config = new ConfigReader(ctx.SystemService);

            int severity = SeverityCalculator.Calculate(
                config, incident.Value, delayHours, alternate);

            int effective = overridden != null ? overridden.Value : severity;

            target["thsn_calculatedseverity"] = new OptionSetValue(severity);
            target["thsn_effectiveseverity"] = new OptionSetValue(effective);

            ctx.Tracing.Trace("R4. Severity: " + severity);

            // ====================================
            // The complaint's existing voucher 
            // ====================================
            Entity voucher = FindActiveVoucher(ctx, pre.Id);

            // ====================================
            // A7 - Minor now: reject voucher, close complaint
            // ====================================
            if (severity == SeverityCalculator.Minor)
            {
                if (voucher != null)
                {
                    Entity update = new Entity("thsn_voucher", voucher.Id);
                    update["statecode"] = new OptionSetValue(1);   // Inactive
                    update["statuscode"] = new OptionSetValue(VoucherRejected);
                    ctx.SystemService.Update(update);
                }

                target["statuscode"] = new OptionSetValue(Closed);
                target["statecode"] = new OptionSetValue(1);       // Inactive
                target["thsn_closurereason"] = new OptionSetValue(NotEligible);

                WriteEvent(ctx, pre, TypeClosed, EventInfoRequested, EventClosed,
                    "System: resubmission is now Minor, closed as not eligible.", null);
                return;
            }

            // ====================================
            // Otherwise: keep the voucher, update its severity
            // ====================================
            EntityReference voucherRef = null;

            if (voucher != null)
            {
                Entity update = new Entity("thsn_voucher", voucher.Id);
                update["thsn_severityapplied"] = new OptionSetValue(severity);
                ctx.SystemService.Update(update);

                voucherRef = voucher.ToEntityReference();
            }

            WriteEvent(ctx, pre, TypeSubmitted, EventInfoRequested, EventUnderReview,
                "Complaint resubmitted for review.", voucherRef);
        }

        // The complaint's active voucher (Pending Approval), or null
        private Entity FindActiveVoucher(PluginContext ctx, Guid complaintId)
        {
            QueryExpression query = new QueryExpression("thsn_voucher");
            query.ColumnSet = new ColumnSet("thsn_severityapplied");
            query.Criteria.AddCondition("thsn_linkedcomplaint", ConditionOperator.Equal, complaintId);
            query.Criteria.AddCondition("statecode", ConditionOperator.Equal, 0);   // Active
            query.TopCount = 1;

            EntityCollection result = ctx.SystemService.RetrieveMultiple(query);
            return result.Entities.Count > 0 ? result.Entities[0] : null;
        }

        // Value from Target if it is being changed, otherwise from PreImage
        private T Get<T>(Entity target, Entity pre, string name)
        {
            if (target.Contains(name))
                return target.GetAttributeValue<T>(name);
            return pre.GetAttributeValue<T>(name);
        }

        // One place that writes an event
        private void WriteEvent(PluginContext ctx, Entity pre, int type,
                                int from, int to, string note, EntityReference voucher)
        {
            EventWriter.WriteEvent(
                ctx.SystemService,
                pre.ToEntityReference(),
                new OptionSetValue(type),
                new EntityReference("systemuser", ctx.Context.UserId),
                new OptionSetValue(from),
                new OptionSetValue(to),
                note,
                voucher);
        }
    }
}
