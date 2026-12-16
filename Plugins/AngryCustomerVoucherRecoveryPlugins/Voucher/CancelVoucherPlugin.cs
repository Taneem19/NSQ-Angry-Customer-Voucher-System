using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using Thsn.Plugins.Common;
using AngryCustomerVoucherRecoveryPlugins.Shared;

namespace AngryCustomerVoucherRecoveryPlugins.Voucher
{
    public class CancelVoucherPlugin : PluginBase
    {
        // Dataverse table logical names
        private const string VoucherTable = "thsn_voucher";
        private const string ComplaintTable = "thsn_complaints";

        // Voucher state values
        private const int ActiveState = 0;
        private const int InactiveState = 1;

        // Voucher status reason values
        private const int IssuedStatus = 642870001;
        private const int CancelledStatus = 2;

        // Complaint Event Type: Voucher Cancelled
        private const int VoucherCancelledEventType = 642870005;

        // Custom API name
        private const string ApiName = "thsn_CancelVoucherV2";

        // Custom API request parameters
        private const string VoucherIdParameter = "VoucherId2";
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

                // Step 1: Verify Custom API
                if (ctx.Context.MessageName != ApiName)
                {
                    ctx.Tracing.Trace(
                        "Different API message. Skipping.");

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

                // Step 3: Validate Justification
                string justification = "";

                if (ctx.Context.InputParameters.Contains(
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

                // Step 5: Validate Voucher State and Status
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

                // Step 6: Retrieve Linked Complaint
                EntityReference complaintRef =
                    voucher.GetAttributeValue<EntityReference>(
                        "thsn_linkedcomplaint");

                // Trace the actual lookup details
                if (complaintRef == null)
                {
                    ctx.Tracing.Trace(
                        "Linked Complaint reference is NULL.");

                    throw new InvalidPluginExecutionException(
                        "Voucher does not have a linked Complaint.");
                }

                ctx.Tracing.Trace(
                    "Actual Complaint Logical Name: " +
                    complaintRef.LogicalName);

                ctx.Tracing.Trace(
                    "Linked Complaint ID: " +
                    complaintRef.Id.ToString());

                // Check empty Complaint GUID
                if (complaintRef.Id == Guid.Empty)
                {
                    throw new InvalidPluginExecutionException(
                        "Linked Complaint ID is empty.");
                }

                // Validate lookup table
                if (!string.Equals(
                    complaintRef.LogicalName,
                    ComplaintTable,
                    StringComparison.OrdinalIgnoreCase))
                {
                    ctx.Tracing.Trace(
                        "Complaint lookup table mismatch. Expected: " +
                        ComplaintTable +
                        ", Actual: " +
                        complaintRef.LogicalName);

                    throw new InvalidPluginExecutionException(
                        "Voucher has an invalid Complaint reference.");
                }

                ctx.Tracing.Trace(
                    "Linked Complaint validated.");

                // Step 7: Prepare Voucher Update
                Entity updateVoucher =
                    new Entity(VoucherTable, voucherId);

                // Cancelled belongs to Inactive state
                updateVoucher["statecode"] =
                    new OptionSetValue(InactiveState);

                updateVoucher["statuscode"] =
                    new OptionSetValue(CancelledStatus);

                // Record cancellation user
                updateVoucher["thsn_cancelledby"] =
                    new EntityReference(
                        "systemuser",
                        initiatingUserId);

                // Record cancellation date
                updateVoucher["thsn_cancelledon"] =
                    DateTime.UtcNow;

                // Record justification
                updateVoucher["thsn_cancellationjustification"] =
                    justification;

                // Step 10: Update Voucher
                ctx.SystemService.Update(updateVoucher);

                ctx.Tracing.Trace(
                    "Voucher updated to Inactive / Cancelled.");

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

                // Step 10: Set Custom API Response
                ctx.Context.OutputParameters["Success"] = true;

                ctx.Context.OutputParameters["CancelVoucherMessage"] =
                    "Voucher cancelled successfully.";

                ctx.Context.OutputParameters["VoucherId"] =
                    voucher.GetAttributeValue<string>(
                        "thsn_vouchernumber") ?? "";

                ctx.Tracing.Trace(
                    "CancelVoucherPlugin completed successfully.");
            }
            catch (InvalidPluginExecutionException)
            {
                // Preserve business validation errors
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