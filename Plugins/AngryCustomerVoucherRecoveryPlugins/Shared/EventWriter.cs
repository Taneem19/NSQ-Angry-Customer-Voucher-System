using Microsoft.Xrm.Sdk;
using System;

namespace AngryCustomerVoucherRecoveryPlugins.Shared
{
    /// <summary>
    /// Creates Complaint Event records.
    /// Can be reused by all plugins and Custom APIs.
    /// </summary>
    public static class EventWriter
    {
        // Table Logical Name
        private const string ComplaintEventTable = "thsn_complaintevent";

        // Column Logical Names
        private const string ComplaintColumn = "thsn_complaint";
        private const string VoucherColumn = "thsn_voucher";
        private const string EventTypeColumn = "thsn_eventtype";
        private const string EventDateColumn = "thsn_eventdate";
        private const string PerformedByColumn = "thsn_performedby";
        private const string FromStatusColumn = "thsn_fromstatus";
        private const string ToStatusColumn = "thsn_tostatus";
        private const string NotifiedColumn = "thsn_notified";
        private const string CommentsColumn = "thsn_comments";

        public static void WriteEvent(
            IOrganizationService service,
            EntityReference complaintRef,
            OptionSetValue eventType,
            EntityReference userRef,
            OptionSetValue fromStatus = null,
            OptionSetValue toStatus = null,
            string comments = null,
            EntityReference voucherRef = null)
        {
            // Basic validation
            if (service == null)
            {
                throw new ArgumentNullException(nameof(service));
            }

            if (complaintRef == null)
            {
                throw new ArgumentNullException(nameof(complaintRef));
            }

            if (eventType == null)
            {
                throw new ArgumentNullException(nameof(eventType));
            }

            if (userRef == null)
            {
                throw new ArgumentNullException(nameof(userRef));
            }

            Entity complaintEvent =
                new Entity(ComplaintEventTable);

            // Required fields
            complaintEvent[ComplaintColumn] = complaintRef;
            complaintEvent[EventTypeColumn] = eventType;
            complaintEvent[PerformedByColumn] = userRef;
            complaintEvent[EventDateColumn] = DateTime.UtcNow;
            complaintEvent[NotifiedColumn] = false;

            // Optional fields
            if (voucherRef != null)
            {
                complaintEvent[VoucherColumn] = voucherRef;
            }

            if (fromStatus != null)
            {
                complaintEvent[FromStatusColumn] = fromStatus;
            }

            if (toStatus != null)
            {
                complaintEvent[ToStatusColumn] = toStatus;
            }

            if (!string.IsNullOrWhiteSpace(comments))
            {
                complaintEvent[CommentsColumn] = comments;
            }

            service.Create(complaintEvent);
        }
    }
}