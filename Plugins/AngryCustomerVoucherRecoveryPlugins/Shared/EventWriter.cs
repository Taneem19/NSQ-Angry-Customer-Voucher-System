using Microsoft.Xrm.Sdk;
using System;

namespace AngryCustomerVoucherRecoveryPlugins.Shared
{
    /// <summary>
    /// Helper class used to create Complaint Event records.
    /// Any plugin can call this helper instead of repeating event creation logic.
    /// </summary>
    public static class EventWriter
    {
        // Table Logical Name
        private const string ComplaintEventTable = "thsn_complaintevent";

        // Column Logical Names
        private const string ComplaintColumn = "thsn_complaint";
        private const string EventTypeColumn = "thsn_eventtype";
        private const string CommentsColumn = "thsn_comments";
        private const string PerformedByColumn = "thsn_performedby";
        private const string EventDateColumn = "thsn_eventdate";
        private const string NotifiedColumn = "thsn_notified";

        public static void WriteEvent(
            IOrganizationService service,
            EntityReference complaintRef,
            string eventType,
            string comments,
            EntityReference userRef)
        {
            // Create Complaint Event record
            Entity complaintEvent = new Entity(ComplaintEventTable);

            // Populate fields
            complaintEvent[ComplaintColumn] = complaintRef;
            complaintEvent[EventTypeColumn] = eventType;
            complaintEvent[CommentsColumn] = comments;
            complaintEvent[PerformedByColumn] = userRef;
            complaintEvent[EventDateColumn] = DateTime.UtcNow;
            complaintEvent[NotifiedColumn] = false;

            // Create record in Dataverse
            service.Create(complaintEvent);
        }
    }
}