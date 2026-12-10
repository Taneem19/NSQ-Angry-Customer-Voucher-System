using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using System.Linq;
using Thsn.Plugins.Shared;

namespace AngryCustomerVoucherRecoveryPlugins.Voucher
{
    /// Prevents approval of a higher-severity complaint when a lower-severity voucher is still Issued for the same customer and booking reference.
    public static class ApprovalGuard
    {
        public static void Check(
            IOrganizationService service,
            ITracingService tracing,
            Guid complaintId)
        {
            if (service == null)
            {
                throw new ArgumentNullException(nameof(service));
            }

            if (complaintId == Guid.Empty)
            {
                throw new InvalidPluginExecutionException(
                    "A valid Complaint ID is required.");
            }

            tracing?.Trace(
                "ApprovalGuard started for Complaint ID: {0}",
                complaintId);

            
             //Retrieve the complaint that the supervisor is currently trying to approve.
            Entity complaint = service.Retrieve(
                "thsn_complaints", // Verify Complaint table logical name
                complaintId,
                new ColumnSet(
                    "thsn_customer",
                    "thsn_bookingreference",
                    "thsn_effectiveseverity"));

            EntityReference customer =
                complaint.GetAttributeValue<EntityReference>(
                    "thsn_customer");

            string bookingReference =
                complaint.GetAttributeValue<string>(
                    "thsn_bookingreference");

            OptionSetValue severity =
                complaint.GetAttributeValue<OptionSetValue>(
                    "thsn_effectiveseverity");

             // Approval validation cannot be performed correctly if any required matching value is missing.
            if (customer == null)
            {
                throw new InvalidPluginExecutionException(
                    "Customer is required before approving the complaint.");
            }

            if (string.IsNullOrWhiteSpace(bookingReference))
            {
                throw new InvalidPluginExecutionException(
                    "Booking Reference is required before approving the complaint.");
            }

            if (severity == null)
            {
                throw new InvalidPluginExecutionException(
                    "Effective Severity is required before approving the complaint.");
            }

            int currentSeverity = severity.Value;

             // Search Voucher records for an Issued voucher having a lower severity than the current complaint
            QueryExpression query =
                new QueryExpression("thsn_voucher");

            query.ColumnSet =
                new ColumnSet(
                    "thsn_vouchernumber",
                    "thsn_severityapplied");

            query.TopCount = 1;

            query.Criteria.AddCondition(
                "statuscode",
                ConditionOperator.Equal,
                BusinessConstants.VoucherStatusReason.Issued);

            // The existing voucher must have lower severity.
            query.Criteria.AddCondition(
                "thsn_severityapplied",
                ConditionOperator.LessThan,
                currentSeverity);

             // Join Voucher.Linked Complaint to the Complaint table's primary ID.
            LinkEntity complaintLink = query.AddLink(
                "thsn_complaints",       
                "thsn_linkedcomplaint",  
                "thsn_complaintsid");  

            // Existing complaint must belong to the same customer.
            complaintLink.LinkCriteria.AddCondition(
                "thsn_customer",
                ConditionOperator.Equal,
                customer.Id);

            // Existing complaint must have the same booking reference.
            complaintLink.LinkCriteria.AddCondition(
                "thsn_bookingreference",
                ConditionOperator.Equal,
                bookingReference.Trim());

            // Do not compare the current complaint with itself.
            complaintLink.LinkCriteria.AddCondition(
                "thsn_complaintsid",
                ConditionOperator.NotEqual,
                complaintId);

            Entity blockingVoucher =
                service.RetrieveMultiple(query)
                       .Entities
                       .FirstOrDefault();

            
            // Stop approval and name the voucher that must be cancelled first.
            
            if (blockingVoucher != null)
            {
                string voucherNumber =
                    blockingVoucher.GetAttributeValue<string>(
                        "thsn_vouchernumber");

                if (string.IsNullOrWhiteSpace(voucherNumber))
                {
                    voucherNumber = blockingVoucher.Id.ToString();
                }

                tracing?.Trace(
                    "Approval blocked by Voucher: {0}",
                    voucherNumber);

                throw new InvalidPluginExecutionException(
                    $"A lower-severity voucher ({voucherNumber}) is still Issued. " +
                    "Cancel that voucher before approving this complaint.");
            }

            tracing?.Trace(
                "ApprovalGuard completed. No blocking voucher was found.");
        }
    }
}