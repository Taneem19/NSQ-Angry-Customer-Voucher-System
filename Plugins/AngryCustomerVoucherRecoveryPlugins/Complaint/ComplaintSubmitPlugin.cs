using AngryCustomerVoucherRecoveryPlugins.Shared;
using Microsoft.Xrm.Sdk;
using System;
using Thsn.Plugins.Common;
using Thsn.Plugins.Shared;

namespace AngryCustomerVoucherRecoveryPlugins.Complaint
{
    public class ComplaintSubmitPlugin : PluginBase
    {
        // Status values 
        private const int Draft = 1;
        private const int Submitted = 642870001;
        private const int UnderReview = 642870002;
        private const int Closed = 642870010;

        // Closure reason 
        private const int NotEligible = 2200;

        // Event status values (thsn_fromstatus / thsn_tostatus on the event)
        private const int EventSubmitted = 642870000;
        private const int EventUnderReview = 642870001;
        private const int EventClosed = 642870004;
        private const int EventDraft = 642870005;

        // Event type (thsn_eventtype)
        private const int TypeSubmitted = 642870000;
        private const int TypeClosed = 642870007;
        protected override void Run(PluginContext ctx)
        {

            ctx.Tracing.Trace("1.Started");
            Entity target = ctx.Target;

            if (target == null || !target.Contains("statuscode"))
                return;

            if (!ctx.Context.PreEntityImages.Contains("PreImage"))
                throw new InvalidPluginExecutionException("Pre Image is required.");

            Entity pre = ctx.Context.PreEntityImages["PreImage"];

            int oldStatus = pre.GetAttributeValue<OptionSetValue>("statuscode").Value;
            int newStatus = target.GetAttributeValue<OptionSetValue>("statuscode").Value;

            ctx.Tracing.Trace("2. Status: " + oldStatus + " -> " + newStatus);
            
            if (oldStatus != Draft || newStatus != Submitted)
                return;

            // ====================================
            // Read values: Target first, else PreImage
            // ====================================
            EntityReference customer = Get<EntityReference>(target, pre, "thsn_customer");
            string booking = Get<string>(target, pre, "thsn_bookingreference");
            OptionSetValue incident = Get<OptionSetValue>(target, pre, "thsn_incidenttype");
            decimal? delayHours = Get<decimal?>(target, pre, "thsn_delaydurationhours");
            bool? alternate = Get<bool?>(target, pre, "thsn_alternateflightofferedwithin24hours");   
            OptionSetValue overridden = Get<OptionSetValue>(target, pre, "thsn_overriddenseverity");

            ctx.Tracing.Trace("3. Values read. Customer null? " + (customer == null)
            + ", Booking: " + booking + ", Incident null? " + (incident == null));
       
            if (customer == null || incident == null || string.IsNullOrWhiteSpace(booking))
                throw new InvalidPluginExecutionException(
                "Customer, Incident Type and Booking Reference are required to submit.");

            booking = booking.Trim();

            // ====================================
            // C4 - Duplicate check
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
            ctx.Tracing.Trace("4. Duplicate check passed");

            // ====================================
            // C15 - Related complaints linked (if any)
            // ====================================

            ComplaintLinker.Link(ctx.SystemService, pre.LogicalName, pre.Id, customer.Id, booking, ctx.Tracing);
            ctx.Tracing.Trace("4a. Related complaints linked");

            // ====================================
            // C5 - Severity
            // ====================================
            ConfigReader config = new ConfigReader(ctx.SystemService);

            int severity = SeverityCalculator.Calculate(
                config, incident.Value, delayHours, alternate);

            int effective = overridden != null ? overridden.Value : severity;

            target["thsn_calculatedseverity"] = new OptionSetValue(severity);
            target["thsn_effectiveseverity"] = new OptionSetValue(effective);
            target["thsn_submittedon"] = DateTime.UtcNow;

            ctx.Tracing.Trace("5. Severity: " + severity);

            // ====================================
            // Voucher first (not for Minor)                    
            // ====================================
            EntityReference voucherRef = null;                  

            if (severity != SeverityCalculator.Minor)           
            {
                Entity voucher = PendingVoucherFactory.Create(pre, severity);
                Guid voucherId = ctx.SystemService.Create(voucher);
                voucherRef = new EntityReference("thsn_voucher", voucherId);
                ctx.Tracing.Trace("5a. Voucher created: " + voucherId);
            }

            // ====================================
            // Event 1 - Draft -> Submitted (done by the user)
            // ====================================
            WriteEvent(ctx, pre, TypeSubmitted, EventDraft, EventSubmitted,
            "Complaint submitted.", voucherRef);                

            // ====================================
            // C6 - Minor -> Submitted -> Closed (System)
            // ====================================
            if (severity == SeverityCalculator.Minor)
            {
                target["statuscode"] = new OptionSetValue(Closed);
                target["statecode"] = new OptionSetValue(1); // Inactive
                target["thsn_closurereason"] = new OptionSetValue(NotEligible);

                WriteEvent(ctx, pre, TypeClosed, EventSubmitted, EventClosed,
                "System: closed as not eligible (Minor severity).", null);   
                return;
            }

            // ====================================
            // Otherwise: Submitted -> Under Review (System)         
            // ====================================
            target["statuscode"] = new OptionSetValue(UnderReview);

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
            voucher                                               
            );
            ctx.Tracing.Trace("Event written: " + type + " from " + from + " to " + to);
        }
    }
}