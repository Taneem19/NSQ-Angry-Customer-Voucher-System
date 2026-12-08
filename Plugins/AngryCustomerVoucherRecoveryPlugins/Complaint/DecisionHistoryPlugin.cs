using AngryCustomerVoucherRecoveryPlugins.Shared;
using Microsoft.Xrm.Sdk;
using System;

namespace AngryCustomerVoucherRecoveryPlugins.Complaint
{
    public class DecisionHistoryPlugin : IPlugin
    {
        private const int RejectDecision = 100000001;
        private const int SendBackDecision = 100000002;

        private const int RejectedEventType = 100000002;
        private const int SentBackEventType = 100000003;

        public void Execute(IServiceProvider serviceProvider)
        {
            IPluginExecutionContext context =
                (IPluginExecutionContext)serviceProvider.GetService(
                    typeof(IPluginExecutionContext));

            if (!context.InputParameters.Contains("Target") ||
                !(context.InputParameters["Target"] is Entity target))
            {
                return;
            }

            if (!context.PreEntityImages.Contains("PreImage"))
            {
                return;
            }

            Entity preImage = context.PreEntityImages["PreImage"];

            OptionSetValue newDecision =
                target.GetAttributeValue<OptionSetValue>("thsn_decision");

            if (newDecision == null)
            {
                return;
            }

            OptionSetValue oldDecision =
                preImage.GetAttributeValue<OptionSetValue>("thsn_decision");

            if (oldDecision != null &&
                oldDecision.Value == newDecision.Value)
            {
                return;
            }

            if (newDecision.Value != RejectDecision &&
                newDecision.Value != SendBackDecision)
            {
                return;
            }

            string comments =
                target.Contains("thsn_decisioncomments")
                    ? target.GetAttributeValue<string>("thsn_decisioncomments")
                    : preImage.GetAttributeValue<string>("thsn_decisioncomments");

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

            OptionSetValue fromStatus =
                preImage.GetAttributeValue<OptionSetValue>("thsn_status");

            OptionSetValue toStatus =
                target.Contains("thsn_status")
                    ? target.GetAttributeValue<OptionSetValue>("thsn_status")
                    : fromStatus;

            EventWriter.WriteEvent(
                service,
                new EntityReference("thsn_complaint", target.Id),
                new OptionSetValue(
                    newDecision.Value == RejectDecision
                        ? RejectedEventType
                        : SentBackEventType),
                new EntityReference(
                    "systemuser",
                    context.InitiatingUserId),
                fromStatus,
                toStatus,
                comments);
        }
    }
}