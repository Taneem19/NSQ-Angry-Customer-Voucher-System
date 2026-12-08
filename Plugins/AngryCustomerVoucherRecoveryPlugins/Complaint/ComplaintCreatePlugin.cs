using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using Thsn.Plugins.Common;

namespace AngryCustomerVoucherRecoveryPlugins.Voucher
{
    // Create of thsn_complaint
    // Stage: PreOperation (20)
    public class ComplaintCreatePlugin : PluginBase
    {
        private const string Table = "thsn_complaints";
        private const int PreOperation = 20;

        // Draft Status Reason
        private const int StatusDraft = 1;

        protected override void Run()
        {
            // Verify correct plugin step
            if (!IsStep("Create", Table, PreOperation))
            {
                Tracing.Trace("Invalid plugin step.");
                return;
            }

            if (Target == null)
            {
                Tracing.Trace("Target is null.");
                return;
            }

            Tracing.Trace("ComplaintCreatePlugin started.");

            // Set Draft Status
            Target["statecode"] = new OptionSetValue(0);
            Target["statuscode"] = new OptionSetValue(StatusDraft);

            Tracing.Trace("Draft status applied.");

            // Populate Requested By
            Target["thsn_requestedby"] =
                new EntityReference(
                    "systemuser",
                    Context.InitiatingUserId);

            Tracing.Trace("Requested By populated.");

            // Remove manually entered Customer Tier
            if (Target.Contains("thsn_customertier"))
            {
                Target.Attributes.Remove("thsn_customertier");
                Tracing.Trace("Existing Customer Tier removed.");
            }

            // Get Customer lookup
            EntityReference customer =
                Target.GetAttributeValue<EntityReference>(
                    "thsn_customerid");

            if (customer == null)
            {
                Tracing.Trace("Customer lookup is empty.");
                return;
            }

            if (customer.LogicalName != "contact")
            {
                Tracing.Trace(
                    $"Invalid customer entity: {customer.LogicalName}");
                return;
            }

            try
            {
                Tracing.Trace(
                    $"Retrieving Contact: {customer.Id}");

                Entity contact =
                    SystemService.Retrieve(
                        "contact",
                        customer.Id,
                        new ColumnSet("thsn_customertier"));

                OptionSetValue tier =
                    contact.GetAttributeValue<OptionSetValue>(
                        "thsn_customertier");

                if (tier != null)
                {
                    Target["thsn_customertier"] = tier;

                    Tracing.Trace(
                        $"Customer Tier copied successfully. Value: {tier.Value}");
                }
                else
                {
                    Tracing.Trace(
                        "Customer Tier not found on Contact.");
                }
            }
            catch (Exception ex)
            {
                Tracing.Trace(
                    $"Error retrieving Contact. Message: {ex.Message}");

                // Do not block complaint creation
            }

            Tracing.Trace("ComplaintCreatePlugin completed.");
        }
    }
}