using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using Thsn.Plugins.Common;

namespace AngryCustomerVoucherRecoveryPlugins.Complaint
{
    // Create of thsn_complaint
    // Stage: PreOperation (20)
    public class ComplaintCreatePlugin : PluginBase
    {
        private const string Table = "thsn_complaints";
        private const int PreOperation = 20;

        // Draft Status Reason
        private const int StatusDraft = 1;

        protected override void Run(PluginContext ctx)
        {
            // Verify correct plugin step
            if (!ctx.IsStep("Create", Table, PreOperation))
            {
                ctx.Tracing.Trace("Invalid plugin step.");
                return;
            }

            if (ctx.Target == null)
            {
                ctx.Tracing.Trace("Target is null.");
                return;
            }

            ctx.Tracing.Trace("ComplaintCreatePlugin started.");
            // Set Draft Status
            ctx.Target["statecode"] = new OptionSetValue(0);
            ctx.Target["statuscode"] = new OptionSetValue(StatusDraft);

            ctx.Tracing.Trace("Draft status applied.");

            // Populate Requested By
            ctx.Target["thsn_requestedby"] =
                new EntityReference(
                    "systemuser",
                    ctx.Context.InitiatingUserId);

            ctx.Tracing.Trace("Requested By populated.");

            // Remove manually entered Customer Tier
            if (ctx.Target.Contains("thsn_customertier"))
            {
                ctx.Target.Attributes.Remove("thsn_customertier");
                ctx.Tracing.Trace("Existing Customer Tier removed.");
            }

            // Get Customer lookup
            EntityReference customer =
                ctx.Target.GetAttributeValue<EntityReference>(
                    "thsn_customerid");

            if (customer == null)
            {
                ctx.Tracing.Trace("Customer lookup is empty.");
                return;
            }

            if (customer.LogicalName != "contact")
            {
                ctx.Tracing.Trace(
                    $"Invalid customer entity: {customer.LogicalName}");
                return;
            }

            try
            {
                ctx.Tracing.Trace(
                    $"Retrieving Contact: {customer.Id}");

                Entity contact =
                    ctx.SystemService.Retrieve(
                        "contact",
                        customer.Id,
                        new ColumnSet("thsn_customertier"));

                OptionSetValue tier =
                    contact.GetAttributeValue<OptionSetValue>(
                        "thsn_customertier");

                if (tier != null)
                {
                    ctx.Target["thsn_customertier"] = tier;

                    ctx.Tracing.Trace(
                        $"Customer Tier copied successfully. Value: {tier.Value}");
                }
                else
                {
                    ctx.Tracing.Trace(
                        "Customer Tier not found on Contact.");
                }
            }
            catch (Exception ex)
            {
                   ctx.Tracing.Trace(
                    $"Error retrieving Contact. Message: {ex.Message}");

                // Do not block complaint creation
            }

               ctx.Tracing.Trace("ComplaintCreatePlugin completed.");
        }
    }
}