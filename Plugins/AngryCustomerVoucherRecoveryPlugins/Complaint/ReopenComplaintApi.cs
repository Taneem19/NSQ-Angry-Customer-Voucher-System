using AngryCustomerVoucherRecoveryPlugins.Shared;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using System.Collections.Generic;
using System.Linq;
using Thsn.Plugins.Common;


public sealed class ReopenComplaintApi : PluginBase
{
    public ReopenComplaintApi()
    {
    }

    protected override void Run(PluginContext ctx)
    {
        var context = ctx.Context;
        var service = ctx.Service;

        Guid complaintId = Guid.Parse(
            context.InputParameters["ComplaintId"].ToString());

        string justification =
            context.InputParameters.Contains("Justification")
                ? context.InputParameters["Justification"]?.ToString()
                : null;

        if (string.IsNullOrWhiteSpace(justification))
        {
            throw new InvalidPluginExecutionException(
                "Justification is mandatory.");
        }

        //-----------------------------------------------------
        // Validate Supervisor
        //-----------------------------------------------------

        Entity complaint = service.Retrieve(
            "thsn_complaints",
            complaintId,
            new ColumnSet(
                "ownerid",
                "statecode",
                "statuscode",
                "thsn_customer",
                "thsn_closurereason"));

        Guid currentUserId = context.InitiatingUserId;

        bool isSupervisor = UserHasSupervisorRole(
            service,
            currentUserId);

        if (!isSupervisor)
        {
            throw new InvalidPluginExecutionException(
                "Only Supervisors can reopen complaints.");
        }

        //-----------------------------------------------------
        // Validate Reopenable Status
        //-----------------------------------------------------

        int statusCode = complaint.GetAttributeValue<OptionSetValue>(
            "statuscode").Value;
        var closureReasonValue =
            complaint.GetAttributeValue<OptionSetValue>(
                "thsn_closurereason");

        if (closureReasonValue == null)
        {
            throw new InvalidPluginExecutionException(
                "Closure reason is required.");
        }

        int closureReason = closureReasonValue.Value;
        bool canReopen =
            closureReason == 2000 ||
            closureReason == 2400 ||
            closureReason == 2100;

        if (!canReopen)
        {
            throw new InvalidPluginExecutionException(
                "Complaint cannot be reopened as Not Eligible, others and Duplicate complaints are not reopenable.");
        }

        //-----------------------------------------------------
        // Load Latest Voucher
        //-----------------------------------------------------

        Entity latestVoucher = GetLatestVoucher(
            service,
            complaintId);

        //-----------------------------------------------------
        // If Issued -> Cancel Voucher
        //-----------------------------------------------------

        if (latestVoucher != null)
        {
            int voucherStatus =
                latestVoucher.GetAttributeValue<OptionSetValue>(
                    "statuscode").Value;

            if (voucherStatus == 642870001)
            {
                Entity cancelVoucher =
                    new Entity(
                        latestVoucher.LogicalName,
                        latestVoucher.Id);

                cancelVoucher["statecode"] = new OptionSetValue(1); // Inactive

                cancelVoucher["statuscode"] =
                    new OptionSetValue(2);

                service.Update(cancelVoucher);
            }
        }

        //-----------------------------------------------------
        // If Superseded
        //-----------------------------------------------------

        if (closureReason == 2400)
        {
            ValidateNoActiveVoucher(
                service,
                complaintId);
        }

        //-----------------------------------------------------
        // Set Complaint = Under Review
        //-----------------------------------------------------

        Entity updateComplaint =
            new Entity(
                "thsn_complaints",
                complaintId);

        updateComplaint["statuscode"] =
            new OptionSetValue(642870002);
        updateComplaint["statecode"] =
    new OptionSetValue(0);

        // CLEAR PROCESSED DECISION INPUTS


        updateComplaint["thsn_decision"] = null;
        updateComplaint["thsn_decisioncomments"] = null;
        updateComplaint["thsn_closurereason"] = null;
        updateComplaint["thsn_closurejustification"] = null;
        updateComplaint["thsn_reopenjustification"] =
            justification;

        service.Update(updateComplaint);

        //-----------------------------------------------------
        // Create Voucher
        //-----------------------------------------------------

        Entity newVoucher = new Entity("thsn_voucher");

        newVoucher["thsn_linkedcomplaint"] =
            complaint.ToEntityReference();

        newVoucher["statuscode"] = new OptionSetValue(1);

        var customerRef = complaint.GetAttributeValue<EntityReference>("thsn_customer");

        if (customerRef != null)
        {
            newVoucher["thsn_customer"] = customerRef;
        }

        if (latestVoucher != null)
        {
            newVoucher["thsn_previousvoucher"] =
                latestVoucher.ToEntityReference();
        }


        Guid newVoucherId =
            ctx.SystemService.Create(newVoucher);

        //-----------------------------------------------------
        // Event History
        //-----------------------------------------------------


        // Map header_statuscode (Complaints) -> thsn_fromstatus (Complaint Event)
        var statusToFromStatusMap = new Dictionary<int, int>
{
    { 1, 642870005 },         // Draft
    { 642870001, 642870000 }, // Submitted
    { 642870002, 642870001 }, // Under Review
    { 642870003, 642870007 }, // Info Requested -> Info - Requested
    { 642870004, 642870003 }, // Approved
    { 642870008, 642870006 }, // Rejected
    { 642870010, 642870004 }  // Closed
};

        var newVoucherRef = new EntityReference("thsn_voucher", newVoucherId);

        // Safely translate the statusCode
        OptionSetValue mappedFromStatus = statusToFromStatusMap.TryGetValue(statusCode, out int mappedValue)
            ? new OptionSetValue(mappedValue)
            : null;

        EventWriter.WriteEvent(
            ctx.SystemService,
            complaint.ToEntityReference(),
            new OptionSetValue(642870006), // Reopened (thsn_eventtype)
            new EntityReference("systemuser", context.InitiatingUserId),
            mappedFromStatus,              // Mapped thsn_fromstatus
            new OptionSetValue(642870001), // To Status (verify if this also needs mapping!)
            justification,
            newVoucherRef);



        //-----------------------------------------------------
        // Output
        //-----------------------------------------------------

        context.OutputParameters["NewVoucherId"] =
            newVoucherId;

        context.OutputParameters["Success"] =
            true;

        context.OutputParameters["Message"] =
            "Complaint reopened successfully.";

    }

    private bool UserHasSupervisorRole(
        IOrganizationService service,
        Guid userId)
    {
        QueryExpression query =
            new QueryExpression("systemuserroles")
            {
                ColumnSet = new ColumnSet(false)
            };

        query.Criteria.AddCondition(
            "systemuserid",
            ConditionOperator.Equal,
            userId);

        LinkEntity roleLink =
            query.AddLink(
                "role",
                "roleid",
                "roleid");

        roleLink.Columns =
            new ColumnSet("name");

        roleLink.EntityAlias = "role";

        EntityCollection results =
            service.RetrieveMultiple(query);

        foreach (Entity row in results.Entities)
        {
            AliasedValue roleName =
                row.GetAttributeValue<AliasedValue>("role.name");

            if (roleName != null &&
                roleName.Value.ToString().Equals(
                    "Supervisor",
                    StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private Entity GetLatestVoucher(
        IOrganizationService service,
        Guid complaintId)
    {
        QueryExpression query =
            new QueryExpression("thsn_voucher")
            {
                ColumnSet = new ColumnSet(true),
                TopCount = 1
            };

        query.Criteria.AddCondition(
            "thsn_linkedcomplaint",
            ConditionOperator.Equal,
            complaintId);

        query.AddOrder(
            "createdon",
            OrderType.Descending);

        return service.RetrieveMultiple(query)
            .Entities
            .FirstOrDefault();
    }

    private void ValidateNoActiveVoucher(
        IOrganizationService service,
        Guid complaintId)
    {
        QueryExpression query =
            new QueryExpression("thsn_voucher")
            {
                ColumnSet = new ColumnSet(false)
            };

        query.Criteria.AddCondition(
            "thsn_linkedcomplaint",
            ConditionOperator.Equal,
            complaintId);

        query.Criteria.AddCondition(
            "statuscode",
            ConditionOperator.In,
            1,//VoucherStatus.PendingApproval,
            642870001//VoucherStatus.Issued
            );

        if (service.RetrieveMultiple(query).Entities.Any())
        {
            throw new InvalidPluginExecutionException(
                "An active voucher already exists.");
        }
    }
}