using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System.Security.Policy;
using System.ServiceModel;
using Thsn.Plugins.Common;

namespace Thsn.Plugins.Complaint
{
    // Create of thsn_complaint, PreOperation (20), synchronous.
    // TDD 4.2.2 row 1 (C17), 4.1; BRD CM-01, AU-02.
    public class ComplaintCreatePlugin : PluginBase
    {
        private const string Table = "thsn_complaints";
        private const int PreOperation = 20;
        private const int StatusDraft = 1;   

        protected override void Run()
        {
            if (!IsStep("Create", Table, PreOperation) || Target == null) return;

            // Draft guard
            Target["statecode"] = new OptionSetValue(0);
            Target["statuscode"] = new OptionSetValue(StatusDraft);

            // Requested By
            Target["thsn_requestedby"] = new EntityReference("systemuser", Context.InitiatingUserId);

            // Customer Tier copied from the Contact
            Target.Attributes.Remove("thsn_customertier");
            var customer = Target.GetAttributeValue<EntityReference>("thsn_customerid");
            if (customer == null || customer.LogicalName != "contact") return;

            try
            {
                var contact = SystemService.Retrieve("contact", customer.Id, new ColumnSet("thsn_customertier"));
                var tier = contact.GetAttributeValue<OptionSetValue>("thsn_customertier");
                if (tier != null) Target["thsn_customertier"] = tier;
            }
            catch (FaultException<OrganizationServiceFault>)
            {
                Tracing.Trace("Contact {0} not found; tier left empty.", customer.Id);
            }
        }
    }
}
