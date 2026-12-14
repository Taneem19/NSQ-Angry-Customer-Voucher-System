using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Messages;
using Microsoft.Xrm.Sdk.Query;
using System;

namespace AngryCustomerVoucherRecoveryPlugins.Complaint
{
    // C15 - link other complaints with the same customer and booking reference
    public static class ComplaintLinker
    {
        // Schema name of the N:N relationship (Complaint to Complaint)
        private const string Relationship = "thsn_Complaints_thsn_Complaints_thsn_Complaints";

        private const int Draft = 1;

        public static void Link(IOrganizationService service, string table,
                                Guid complaintId, Guid customerId, string booking,
                                ITracingService tracing)
        {
            // Clear the old links first, so a resubmission with a changed booking is correct
            RemoveLinks(service, table, complaintId);

            // ====================================
            // Find the other submitted complaints with the same customer and booking
            // ====================================
            QueryExpression query = new QueryExpression(table);
            query.ColumnSet = new ColumnSet(false);
            query.Criteria.AddCondition(table + "id", ConditionOperator.NotEqual, complaintId);
            query.Criteria.AddCondition("thsn_customer", ConditionOperator.Equal, customerId);
            query.Criteria.AddCondition("thsn_bookingreference", ConditionOperator.Equal, booking);
            query.Criteria.AddCondition("statuscode", ConditionOperator.NotEqual, Draft);

            EntityCollection others = service.RetrieveMultiple(query);

            tracing.Trace("C15: Current complaint = " + complaintId);
            tracing.Trace("C15: Booking = " + booking);
            tracing.Trace("C15: Matching complaints found = " + others.Entities.Count);

            // ====================================
            // Link each one, in both directions so it shows on both complaints
            // ====================================
            foreach (Entity other in others.Entities)
            {
                tracing.Trace("C15: Linking Complaint = " + other.Id);

                AddLink(service, table, complaintId, other.Id);   // this -> other
    

                tracing.Trace("C15: Association Completed = " + other.Id);
            }
        }

        // Creates one link. If it already exists, it is ignored.
        private static void AddLink(IOrganizationService service, string table,
                                    Guid fromId, Guid toId)
        {
            EntityReferenceCollection related = new EntityReferenceCollection();
            related.Add(new EntityReference(table, toId));

            // A table linked to itself needs the role to say which side we are
            Relationship relationship = new Relationship(Relationship);
            relationship.PrimaryEntityRole = EntityRole.Referenced;

            try
            {
                service.Associate(table, fromId, relationship, related);
            }
            catch (Exception ex)
            {
                // Already linked: fine, ignore it. Any other error is a real problem.
                string text = ex.Message == null ? "" : ex.Message.ToLowerInvariant();

                if (!text.Contains("duplicate") && !text.Contains("already exists"))
                    throw;
            }
        }
        // Removes existing links using the selected relationship role
        private static void RemoveLinks(
            IOrganizationService service,
            string table,
            Guid complaintId)
        {
            RemoveLinks(
                service,
                table,
                complaintId,
                EntityRole.Referenced);
        }

        // Removes links for the specified relationship role
        private static void RemoveLinks(
            IOrganizationService service,
            string table,
            Guid complaintId,
            EntityRole role)
        {
            Relationship relationship = new Relationship(Relationship);
            relationship.PrimaryEntityRole = role;

            QueryExpression linked = new QueryExpression(table);
            linked.ColumnSet = new ColumnSet(false);

            RetrieveRequest request = new RetrieveRequest();
            request.Target = new EntityReference(table, complaintId);
            request.ColumnSet = new ColumnSet(false);

            request.RelatedEntitiesQuery = new RelationshipQueryCollection();
            request.RelatedEntitiesQuery.Add(relationship, linked);

            RetrieveResponse response =
                (RetrieveResponse)service.Execute(request);

            if (!response.Entity.RelatedEntities.Contains(relationship))
                return;

            EntityReferenceCollection existing =
                new EntityReferenceCollection();

            foreach (Entity entity in
                response.Entity.RelatedEntities[relationship].Entities)
            {
                existing.Add(new EntityReference(table, entity.Id));
            }

            if (existing.Count > 0)
            {
                service.Disassociate(
                    table,
                    complaintId,
                    relationship,
                    existing);
            }
        }

    }
}