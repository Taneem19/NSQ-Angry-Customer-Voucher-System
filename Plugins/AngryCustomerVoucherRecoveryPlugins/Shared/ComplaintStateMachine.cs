using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using System.Collections.Generic;
using Thsn.Plugins.Common;

namespace THSN.AngryCustomerRecoveryVoucherSystem.Plugins
{
    public class ComplaintStateTransitionPlugin : PluginBase
    {
        protected override void Run(PluginContext ctx)
        {
            Entity target = ctx.Target;

            if (!target.Contains("statuscode"))
            {
                return;
            }   

            Entity preImage = ctx.Context.PreEntityImages.Contains("PreImage")
            ? ctx.Context.PreEntityImages["PreImage"]
    :       null;

            int currentStatus =
                preImage.GetAttributeValue<OptionSetValue>(
                    "statuscode").Value;

            int newStatus =
                target.GetAttributeValue<OptionSetValue>(
                    "statuscode").Value;

            if (currentStatus == newStatus)
            {
                return;
            }

            string actor;

            if (ctx.Context.Depth > 1)
            {
                actor = "System";
            }
            else if (IsSupervisor(ctx))
            {
                actor = "Supervisor";
            }
            else
            {
                actor = "Executive";
            }

            bool isOwner = false;

            if (preImage.Contains("ownerid"))
            {
                EntityReference owner =
                    preImage.GetAttributeValue<EntityReference>(
                        "ownerid");

                isOwner = owner != null
                       && owner.Id ==
                          ctx.Context.UserId;
            }

            ValidateTransition(
                currentStatus,
                newStatus,
                actor,
                isOwner);
        }

        private void ValidateTransition(
            int fromStatus,
            int toStatus,
            string actor,
            bool isOwner)
        {
            var transitions =
                new Dictionary<string, string>
                {
                    { "1|642870001", "Executive" },     // Draft -> Submitted

                    { "642870001|2", "System" },        // Submitted -> Closed
                    { "642870001|642870002", "System" },// Submitted -> Under Review

                    { "642870002|642870004", "Supervisor" }, // Under Review -> Approved
                    { "642870002|642870005", "Supervisor" }, // Under Review -> Rejected
                    { "642870002|642870003", "Supervisor" }, // Under Review -> Info Requested

                    { "642870003|642870002", "Executive" }, // Info Requested -> Under Review

                    { "642870004|2", "System" }, // Approved -> Closed
                    { "642870005|2", "System" }, // Rejected -> Closed

                    { "2|642870002", "Supervisor" } // Closed -> Under Review
                };

            string key = fromStatus + "|" + toStatus;

            if (!transitions.ContainsKey(key))
            {
                throw new InvalidPluginExecutionException(
                    "The selected status transition is not allowed.");
            }

            if (transitions[key] != actor)
            {
                throw new InvalidPluginExecutionException(
                    $"Only {transitions[key]} may perform this status transition.");
            }

            // Draft -> Submitted (Owner only)
            if (fromStatus == 1
                && toStatus == 642870001
                && !isOwner)
            {
                throw new InvalidPluginExecutionException(
                    "Only the complaint owner can submit a complaint.");
            }
        }

        private bool IsSupervisor(PluginContext ctx)
        {
            QueryExpression query =
                new QueryExpression("role")
                {
                    ColumnSet = new ColumnSet("name")
                };

            LinkEntity roleUser =
                query.AddLink(
                    "systemuserroles",
                    "roleid",
                    "roleid");

            roleUser.LinkCriteria.AddCondition(
                "systemuserid",
                ConditionOperator.Equal,
                ctx.Context.UserId);

            EntityCollection roles =
                ctx.Service.RetrieveMultiple(query);

            foreach (Entity role in roles.Entities)
            {
                string roleName =
                    role.GetAttributeValue<string>("name");

                if (!string.IsNullOrWhiteSpace(roleName)
                    && roleName.Equals(
                        "Supervisor",
                        StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}