using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using Thsn.Plugins.Common;
using AngryCustomerVoucherRecoveryPlugins.Shared;

namespace AngryCustomerVoucherRecoveryPlugins.Voucher
{
    public class CancelVoucherPlugin : PluginBase
    {
        // Voucher table
        private const string VoucherTable = "thsn_voucher";

        // Voucher state values
        private const int ActiveState = 0;
        private const int InactiveState = 1;

        // Voucher status reason values
        private const int IssuedStatus = 642870001;
        private const int CancelledStatus = 2;

        // Complaint Event Type: Voucher Cancelled
        private const int VoucherCancelledEventType = 642870005;

        // Custom API configuration
        private const string ApiName = "thsn_CancelVoucher";
        private const string VoucherIdParameter = "VoucherId";
        private const string JustificationParameter = "Justification";

        // Security role
        private const string SupervisorRoleName = "Supervisor";

        // Maximum justification length from TDD
        private const int MaxJustificationLength = 1000;

        protected override void Run(PluginContext ctx)
        {
            try
            {
                ctx.Tracing.Trace(
                    "CancelVoucherPlugin started.");

                // Step 1: Verify Custom API message
                ctx.Tracing.Trace("MessageName = " + ctx.Context.MessageName);

                if (!string.Equals(ctx.Context.MessageName, ApiName, StringComparison.OrdinalIgnoreCase))
                {
                    ctx.Tracing.Trace("Different API message. Plugin skipped.");
                    return;
                }

                // Step 2: Identify initiating user
                Guid initiatingUserId =
                    ctx.Context.InitiatingUserId;

                if (initiatingUserId == Guid.Empty)
                {
                    throw new InvalidPluginExecutionException(
                        "Unable to identify the initiating user.");
                }

                // Step 3: Validate Supervisor role
                if (!HasSupervisorRole(ctx, initiatingUserId))
                {
                    throw new InvalidPluginExecutionException(
                        "Only a Supervisor can cancel a voucher.");
                }

                ctx.Tracing.Trace(
                    "Supervisor authorization successful.");

                // Step 4: Validate VoucherId
                if (!ctx.Context.InputParameters.Contains(
                    VoucherIdParameter))
                {
                    throw new InvalidPluginExecutionException(
                        "VoucherId is required.");
                }

                object voucherParameter =
                    ctx.Context.InputParameters[VoucherIdParameter];

                if (!(voucherParameter is Guid))
                {
                    throw new InvalidPluginExecutionException(
                        "VoucherId must be a valid GUID.");
                }

                Guid voucherId = (Guid)voucherParameter;

                if (voucherId == Guid.Empty)
                {
                    throw new InvalidPluginExecutionException(
                        "VoucherId cannot be empty.");
                }

                ctx.Tracing.Trace(
                    "VoucherId validated.");

                // Step 5: Validate justification
                if (!ctx.Context.InputParameters.Contains(
                    JustificationParameter))
                {
                    throw new InvalidPluginExecutionException(
                        "Cancellation justification is required.");
                }

                string justification =
                    ctx.Context.InputParameters[
                        JustificationParameter] as string;

                if (string.IsNullOrWhiteSpace(justification))
                {
                    throw new InvalidPluginExecutionException(
                        "Cancellation justification is required.");
                }

                justification = justification.Trim();

                if (justification.Length > MaxJustificationLength)
                {
                    throw new InvalidPluginExecutionException(
                        "Cancellation justification cannot exceed 1000 characters.");
                }

                ctx.Tracing.Trace(
                    "Cancellation justification validated.");

                // Step 6: Retrieve Voucher
                Entity voucher = ctx.SystemService.Retrieve(
                    VoucherTable,
                    voucherId,
                    new ColumnSet(
                        "statecode",
                        "statuscode",
                        "thsn_vouchernumber",
                        "thsn_linkedcomplaint"
                    )
                );

                ctx.Tracing.Trace(
                    "Voucher retrieved successfully.");

                // Step 7: Validate Voucher state and status
                OptionSetValue state =
                    voucher.GetAttributeValue<OptionSetValue>(
                        "statecode");

                OptionSetValue status =
                    voucher.GetAttributeValue<OptionSetValue>(
                        "statuscode");

                if (state == null ||
                    state.Value != ActiveState ||
                    status == null ||
                    status.Value != IssuedStatus)
                {
                    throw new InvalidPluginExecutionException(
                        "Only active Issued vouchers can be cancelled.");
                }

                ctx.Tracing.Trace(
                    "Voucher is Active and Issued.");

                // Step 8: Retrieve linked Complaint
                EntityReference complaintRef =
                    voucher.GetAttributeValue<EntityReference>(
                        "thsn_linkedcomplaint");

                if (complaintRef == null ||
                    complaintRef.Id == Guid.Empty)
                {
                    throw new InvalidPluginExecutionException(
                        "Voucher does not have a linked Complaint.");
                }

                if (complaintRef.LogicalName != "thsn_complaints")
                {
                    throw new InvalidPluginExecutionException(
                        "Voucher has an invalid Complaint reference.");
                }

                ctx.Tracing.Trace(
                    "Linked Complaint validated.");

                // Step 9: Prepare Voucher update
                Entity updateVoucher =
                    new Entity(VoucherTable, voucherId);

                updateVoucher["statecode"] =
                    new OptionSetValue(InactiveState);

                updateVoucher["statuscode"] =
                    new OptionSetValue(CancelledStatus);

                // Record the initiating Supervisor
                updateVoucher["thsn_cancelledby"] =
                    new EntityReference(
                        "systemuser",
                        initiatingUserId);

                // Record cancellation timestamp
                updateVoucher["thsn_cancelledon"] =
                    DateTime.UtcNow;

                // Save justification
                updateVoucher["thsn_cancellationjustification"] =
                    justification;

                // Step 10: Update Voucher
                ctx.SystemService.Update(updateVoucher);

                ctx.Tracing.Trace(
                    "Voucher updated to Cancelled.");

                // Step 11: Create Complaint Event
                EventWriter.WriteEvent(
                    ctx.SystemService,
                    complaintRef,
                    new OptionSetValue(
                        VoucherCancelledEventType),
                    new EntityReference(
                        "systemuser",
                        initiatingUserId),
                    comments: justification,
                    voucherRef: new EntityReference(
                        VoucherTable,
                        voucherId)
                );

                ctx.Tracing.Trace(
                    "Voucher Cancelled Complaint Event created.");

                // Step 12: Set Custom API response
                ctx.Context.OutputParameters["SuccessParameter"] = true;

                ctx.Context.OutputParameters["CancelVoucherMessage"] =
                    "Voucher cancelled successfully.";

                ctx.Tracing.Trace(
                    "CancelVoucherPlugin completed successfully.");
            }
            catch (InvalidPluginExecutionException)
            {
                // Preserve business validation messages
                throw;
            }
            catch (Exception ex)
            {
                ctx.Tracing.Trace(
                    "Unexpected error in CancelVoucherPlugin: " +
                    ex.ToString());

                throw new InvalidPluginExecutionException(
                    "An unexpected error occurred while cancelling the voucher.");
            }
        }

        // Checks whether the initiating user has the Supervisor role.
        // Supports roles assigned directly and through a team.
        private bool HasSupervisorRole(
            PluginContext ctx,
            Guid userId)
        {
            // Check directly assigned security roles
            QueryExpression directRoleQuery =
                new QueryExpression("systemuserroles")
                {
                    ColumnSet = new ColumnSet(false)
                };

            directRoleQuery.Criteria.AddCondition(
                "systemuserid",
                ConditionOperator.Equal,
                userId);

            LinkEntity directRoleLink =
                directRoleQuery.AddLink(
                    "role",
                    "roleid",
                    "roleid",
                    JoinOperator.Inner);

            directRoleLink.LinkCriteria.AddCondition(
                "name",
                ConditionOperator.Equal,
                SupervisorRoleName);

            EntityCollection directRoles =
                ctx.SystemService.RetrieveMultiple(
                    directRoleQuery);

            if (directRoles.Entities.Count > 0)
            {
                return true;
            }

            // Check security roles assigned through teams
            QueryExpression teamRoleQuery =
                new QueryExpression("team")
                {
                    ColumnSet = new ColumnSet(false)
                };

            LinkEntity membershipLink =
                teamRoleQuery.AddLink(
                    "teammembership",
                    "teamid",
                    "teamid",
                    JoinOperator.Inner);

            membershipLink.LinkCriteria.AddCondition(
                "systemuserid",
                ConditionOperator.Equal,
                userId);

            LinkEntity teamRolesLink =
                membershipLink.AddLink(
                    "teamroles",
                    "teamid",
                    "teamid",
                    JoinOperator.Inner);

            LinkEntity roleLink =
    teamRolesLink.AddLink(
        "role",
        "roleid",
        "roleid",
        JoinOperator.Inner);

            roleLink.LinkCriteria.AddCondition(
                "name",
                ConditionOperator.Equal,
                SupervisorRoleName);

            EntityCollection teamRoles =
                ctx.SystemService.RetrieveMultiple(
                    teamRoleQuery);

            return teamRoles.Entities.Count > 0;
        }
    }
}