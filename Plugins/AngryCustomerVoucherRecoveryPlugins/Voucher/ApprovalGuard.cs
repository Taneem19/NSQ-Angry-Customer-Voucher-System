using Microsoft.Xrm.Sdk;
using Micrsoft.Xrm.Sdk.Query;
using System.Linq;

namespace AngryCustomerVoucherRecoveryPlugins.Voucher
{
    public static class ApprovalGuard
    {
        public static void Check(
            IOrganizationService service,
            ITracingService tracing,
            Guid complaintId)
        {
            // Get current complaint
            Entity complaint =
                service.Retrieve(
                    "thsn_complaint",
                    complaintId,
                    new ColumnSet(
                        "thsn_customerid",
                        "thsn_bookingreference",
                        "thsn_effectiveseverity"));

            EntityReference customer =
                complaint.GetAttributeValue<EntityReference>(
                    "thsn_customerid");

            string bookingReference =
                complaint.GetAttributeValue<string>(
                    "thsn_bookingreference");

            OptionSetValue severity =
                complaint.GetAttributeValue<OptionSetValue>(
                    "thsn_effectiveseverity");

            if (customer == null || severity == null)
                return;

            int currentSeverity = severity.Value;

            // Look for issued vouchers
            QueryExpression query =
                new QueryExpression("thsn_voucher");

            query.ColumnSet =
                new ColumnSet(
                    "thsn_vouchernumber",
                    "thsn_severityapplied");

            query.Criteria.AddCondition(
                "statuscode",
                ConditionOperator.Equal,
                Constants.VoucherStatus.Issued);

            // Lower severity than current complaint
            query.Criteria.AddCondition(
                "thsn_severityapplied",
                ConditionOperator.LessThan,
                currentSeverity);

            LinkEntity complaintLink =
                query.AddLink(
                    "thsn_complaint",
                    "thsn_complaintid",
                    "thsn_complaintid");

            complaintLink.LinkCriteria.AddCondition(
                "thsn_customerid",
                ConditionOperator.Equal,
                customer.Id);

            complaintLink.LinkCriteria.AddCondition(
                "thsn_bookingreference",
                ConditionOperator.Equal,
                bookingReference);

            complaintLink.LinkCriteria.AddCondition(
                "thsn_complaintid",
                ConditionOperator.NotEqual,
                complaintId);

            Entity blockingVoucher =
                service.RetrieveMultiple(query)
                       .Entities
                       .FirstOrDefault();

            if (blockingVoucher != null)
            {
                string voucherNumber =
                    blockingVoucher.GetAttributeValue<string>(
                        "thsn_vouchernumber");

                throw new InvalidPluginExecutionException(
                    $"A lower severity voucher ({voucherNumber}) is still Issued. Cancel it before approving this complaint.");
            }
        }
    }
}