using Microsoft.Xrm.Sdk;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AngryCustomerVoucherRecoveryPlugins.Voucher
{
    public class DecisionHistoryPlugin : IPlugin
    {
        private const int Reject = 1100;
        private const int SendBack = 1110;

        public void Execute(IServiceProvider serviceProvider)
        {
            IPluginExecutionContext context =
                (IPluginExecutionContext)serviceProvider.GetService(typeof(IPluginExecutionContext));

            if (!(context.InputParameters.Contains("Target") &&
                  context.InputParameters["Target"] is Entity target))
            {
                return;
            }

            if (!context.PreEntityImages.Contains("PreImage"))
            {
                return;
            }

            Entity preImage = context.PreEntityImages["PreImage"];

            OptionSetValue decision =
                target.GetAttributeValue<OptionSetValue>("thsn_decision");

            if (decision == null)
            {
                return;
            }
            OptionSetValue oldDecision =
            preImage.GetAttributeValue<OptionSetValue>("thsn_decision");

            if (oldDecision != null &&
                oldDecision.Value == decision.Value)
            {
                return;
            }

            string comments =
                target.Contains("thsn_decisioncomments")
                    ? target.GetAttributeValue<string>("thsn_decisioncomments")
                    : preImage.GetAttributeValue<string>("thsn_decisioncomments");

            bool isRejectOrSendBack =
                decision.Value == Reject ||
                decision.Value == SendBack;

            if (!isRejectOrSendBack)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(comments))
            {
                throw new InvalidPluginExecutionException(
                    "Comments are mandatory for Reject and Send Back.");
            }

            IOrganizationServiceFactory serviceFactory =
                (IOrganizationServiceFactory)serviceProvider.GetService(
                    typeof(IOrganizationServiceFactory));

            IOrganizationService service =
                serviceFactory.CreateOrganizationService(context.UserId);

            Entity eventRecord = new Entity("thsn_complaintevent");

            eventRecord["thsn_complaintid"] =
                new EntityReference(
                    "thsn_complaint",
                    target.Id);

            eventRecord["thsn_eventtype"] =
                new OptionSetValue(
                    decision.Value == Reject
                        ? 100000002   // Rejected Event Type
                        : 100000003); // Send Back Event Type

            eventRecord["thsn_comments"] = comments;

            eventRecord["thsn_performedby"] =
                new EntityReference(
                    "systemuser",
                    context.InitiatingUserId);

            eventRecord["thsn_eventdate"] = DateTime.UtcNow;

            service.Create(eventRecord);
        }
    }
}
