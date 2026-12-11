using System;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;

namespace AngryCustomerVoucherRecoveryPlugins.Complaint
{
    // C4 / C19: TDD 4.3.1, BRD CM-07, CM-05.
    public static class ComplaintDuplicateCheck
    {
        // Returns the earliest OTHER submitted complaint with the same key, or null.
        public static Entity FindOriginal(IOrganizationService service, string table, Guid thisId,
            Guid customerId, string bookingReference, int incidentType, int draftStatus)
        {
            var query = new QueryExpression(table)
            {
                ColumnSet = new ColumnSet("thsn_complaintnumber", "statuscode", "thsn_incidenttype"),
                TopCount = 1
            };
            query.Criteria.AddCondition(table + "id", ConditionOperator.NotEqual, thisId);      
            query.Criteria.AddCondition("thsn_customer", ConditionOperator.Equal, customerId);
            query.Criteria.AddCondition("thsn_bookingreference", ConditionOperator.Equal, bookingReference); // not case-sensitive in Dataverse (A12)
            query.Criteria.AddCondition("thsn_incidenttype", ConditionOperator.Equal, incidentType);
            query.Criteria.AddCondition("statuscode", ConditionOperator.NotEqual, draftStatus);  // other Drafts are ignored
            query.Orders.Add(new OrderExpression("createdon", OrderType.Ascending));             // earliest first

            var result = service.RetrieveMultiple(query);   // no statecode filter: closed complaints count too
            return result.Entities.Count > 0 ? result.Entities[0] : null;
        }

        public static string Message(Entity original, string bookingReference)
        {
            return string.Format(
                "Complaint {0} ({1}) already exists for this customer, Booking Reference {2} and incident type {3}. " +
                "A duplicate cannot be submitted. This complaint stays as a Draft.",
                original.GetAttributeValue<string>("thsn_complaintnumber"),
                Label(original, "statuscode"), bookingReference, Label(original, "thsn_incidenttype"));
        }

        private static string Label(Entity entity, string column)
        {
            return entity.FormattedValues.Contains(column) ? entity.FormattedValues[column] : "";
        }
    }
}

