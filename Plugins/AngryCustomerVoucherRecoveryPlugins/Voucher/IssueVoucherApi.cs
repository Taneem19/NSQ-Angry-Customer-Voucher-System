using AngryCustomerVoucherRecoveryPlugins.Shared;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using System.Linq;
using Thsn.Plugins.Common;
using Thsn.Plugins.Shared;


namespace AngryCustomerVoucherRecoveryPlugins.Voucher
{
    //(VI-01)Update existing voucher to Issued , (VI-02) Calculate configured voucher amount & (VI-03) expiry date ,(V4)    Idempotent: a second call never issues twice
    public class IssueVoucherApi : PluginBase
    {
        protected override void Run(PluginContext ctx)
        {
            ctx.Tracing.Trace("IssueVoucherApi execution started.");

            //STEP 1: Read and validate the Complaint input parameter.
            EntityReference complaintReference = GetComplaintParameter(ctx);

            // STEP 2: Find the single ACTIVE voucher (Pending Approval or Issued).

            Entity voucher = GetActiveVoucher(ctx, complaintReference.Id);

            // V4 IDEMPOTENCY: already Issued -> report success and change nothing.

            OptionSetValue currentStatus =

                voucher.GetAttributeValue<OptionSetValue>("statuscode");

            if (currentStatus != null &&

                currentStatus.Value ==

                    BusinessConstants.VoucherStatusReason.Issued)

            {

                ctx.Context.OutputParameters["thsn_Success"] = true;

                ctx.Context.OutputParameters["thsn_Message"] =

                    "Voucher already issued.";

                ctx.Context.OutputParameters["thsn_Voucher"] =

                    new EntityReference("thsn_voucher", voucher.Id);

                ctx.Tracing.Trace(

                    "Voucher {0} already Issued. Nothing changed.",

                    voucher.Id);

                return;

            }

            // Safety: only a Pending Approval voucher may be issued.

            if (currentStatus == null ||

                currentStatus.Value !=

                    BusinessConstants.VoucherStatusReason.PendingApproval)

            {

                throw new InvalidPluginExecutionException(

                    "The active voucher is not in Pending Approval status.");

            }

            // STEP 3: Retrieve the Complaint values needed to calculate the voucher amount and populate the Voucher.

            Entity complaint = ctx.Service.Retrieve(
                complaintReference.LogicalName,
                complaintReference.Id,
                new ColumnSet(
                    "thsn_effectiveseverity",
                    "thsn_customertier",
                    "thsn_customer",
                    "thsn_incidenttype",
                    "thsn_decidedby",
                    "thsn_decidedon"));

            OptionSetValue effectiveSeverity =
                complaint.GetAttributeValue<OptionSetValue>(
                    "thsn_effectiveseverity");

            OptionSetValue customerTier =
                complaint.GetAttributeValue<OptionSetValue>(
                    "thsn_customertier");

            EntityReference customer =
                complaint.GetAttributeValue<EntityReference>(
                    "thsn_customer");

            OptionSetValue incidentType =
                complaint.GetAttributeValue<OptionSetValue>(
                    "thsn_incidenttype");

            ValidateComplaintData(
                effectiveSeverity,
                customerTier,
                customer);
            //  the approving Supervisor, saved on the Complaint by the decision step.

            EntityReference decidedBy =

                complaint.GetAttributeValue<EntityReference>("thsn_decidedby");

            DateTime? decidedOn =

                complaint.GetAttributeValue<DateTime?>("thsn_decidedon");

            if (decidedBy == null || decidedOn == null)

            {

                throw new InvalidPluginExecutionException(

                    "The Supervisor approval details are missing on the " +

                    "Complaint. A voucher can be issued only after approval.");

            }

            //STEP 4: Read the displayed Choice labels.
            string severityName =
                GetChoiceLabel(
                    complaint,
                    "thsn_effectiveseverity",
                    "Effective Severity");

            string tierName =
                GetChoiceLabel(
                    complaint,
                    "thsn_customertier",
                    "Customer Tier");

            ctx.Tracing.Trace(
                "Effective Severity: {0}, Customer Tier: {1}",
                severityName,
                tierName);


            ConfigReader configuration =
                new ConfigReader(ctx.SystemService);

            //STEP 5: Determine the correct Configuration key.

            string bandConfigurationKey =
                GetBandConfigurationKey(
                    severityName,
                    tierName);

            //STEP 6: Read the configured minimum and maximum amount.
            decimal minimumAmount =
                configuration.GetMinNumber(
                    bandConfigurationKey);

            decimal maximumAmount =
                configuration.GetMaxNumber(
                    bandConfigurationKey);

            // STEP 7: Read the configured amount-selection rule - MIDPOINT

            string amountSelectionRule =
                    configuration.GetText(
                        BusinessConstants.ConfigurationKey
                            .AmountSelectionRule);

            // STEP 8 : Read the configured rounding step - INR 50
            decimal roundingStep =
                configuration.GetNumber(
                    BusinessConstants.ConfigurationKey
                        .AmountRoundingStep);

            //STEP 9: Calculate the final Voucher Amount.
            decimal voucherAmount =
                CalculateVoucherAmount(
                    minimumAmount,
                    maximumAmount,
                    amountSelectionRule,
                    roundingStep);

            // Defensive check: Calculated amount must remain inside the configured band.
            if (voucherAmount < minimumAmount ||
                    voucherAmount > maximumAmount)
            {
                throw new InvalidPluginExecutionException(
                    "The calculated Voucher Amount is outside " +
                    "the configured voucher band.");
            }

            //STEP 10:Read configured voucher validity- (default - 90 days)

            decimal validityDaysValue =
                configuration.GetNumber(
                    BusinessConstants.ConfigurationKey
                        .VoucherValidityDays);

            if (validityDaysValue <= 0 ||
                validityDaysValue !=
                Math.Truncate(validityDaysValue))
            {
                throw new InvalidPluginExecutionException(
                    "Configuration setting " +
                    BusinessConstants.ConfigurationKey
                        .VoucherValidityDays +
                    " must contain a positive whole number.");
            }

            int validityDays =
                Convert.ToInt32(validityDaysValue);


            // STEP 11:Calculate Issue Date and Expiry Date.
            DateTime issuedOnUtc =
                    DateTime.UtcNow;

            DateTime issueDate =
                issuedOnUtc.Date;

            DateTime expiryDate =
                issueDate.AddDays(validityDays);

            // STEP 12: Send Only the required changed fields are back to Dataverse
            Entity voucherUpdate =
                new Entity(
                    "thsn_voucher",
                    voucher.Id);

            voucherUpdate["thsn_voucheramount"] =
                new Money(voucherAmount);

            voucherUpdate["thsn_issuedate"] =
                issueDate;

            voucherUpdate["thsn_expirydate"] =
                expiryDate;

            voucherUpdate["thsn_issuedon"] =
                issuedOnUtc;


            // business user who authorised issuance (AU-02, A16).

            voucherUpdate["thsn_issuedby"] = decidedBy;
            voucherUpdate["thsn_approvedby"] = decidedBy;

            voucherUpdate["thsn_approvaldate"] = decidedOn.Value;

            voucherUpdate["thsn_severityapplied"] =

                new OptionSetValue(effectiveSeverity.Value);

            voucherUpdate["thsn_tierapplied"] =

                new OptionSetValue(customerTier.Value);


            // Change Status Reason from Pending Approval to Issued.
            if (incidentType != null)
            {
                voucherUpdate["thsn_incidenttypeapplied"] =
                    new OptionSetValue(
                        incidentType.Value);
            }

            // Change Status Reason from Pending Approval to Issued.
            voucherUpdate["statuscode"] =
                new OptionSetValue(
                    BusinessConstants
                        .VoucherStatusReason
                        .Issued);

            // STEP 13:Update the existing Voucher.
            // system service, because Voucher Amount is field-secured.
            ctx.SystemService.Update(voucherUpdate);
            ctx.Tracing.Trace(
                "Voucher {0} updated to Issued.",
                voucher.Id);

            // STEP 14: Create the Voucher Issued Complaint Event.

            // Create a Voucher Issued Complaint Event.
            // From Status = Pending Approval
            // To Status   = Issued

            EventWriter.WriteEvent(
                ctx.SystemService,
                complaintReference,
                new OptionSetValue(
                    BusinessConstants.ComplaintEventType.VoucherIssued),
                decidedBy,

                // Previous Voucher lifecycle status.
                fromStatus: new OptionSetValue(
                    BusinessConstants.ComplaintEventStatus.PendingApproval),

                // New Voucher lifecycle status.
                toStatus: new OptionSetValue(
                    BusinessConstants.ComplaintEventStatus.Issued),

                comments: "Voucher issued successfully.",

                voucherRef: new EntityReference(
                    "thsn_voucher",
                    voucher.Id));

            //STEP 15:Return Custom API response properties.

            ctx.Context.OutputParameters["thsn_Success"] =
                true;

            ctx.Context.OutputParameters["thsn_Message"] =
                    "Voucher issued successfully.";

            ctx.Context.OutputParameters["thsn_Voucher"] =
                    new EntityReference(
                        "thsn_voucher",
                        voucher.Id);

            ctx.Tracing.Trace(
                    "IssueVoucherApi execution completed successfully.");
        }
        // Reads and validates the Custom API Complaint parameter.
        private static EntityReference GetComplaintParameter(
            PluginContext ctx)
        {
            const string parameterName = "thsn_Complaint";

            if (!ctx.Context.InputParameters.Contains(parameterName))
            {
                throw new InvalidPluginExecutionException(
                    "Complaint is required.");
            }

            EntityReference complaintReference =
                ctx.Context.InputParameters[parameterName]
                as EntityReference;

            // Ensure the reference contains a valid Complaint ID.
            if (complaintReference == null ||
                complaintReference.Id == Guid.Empty)
            {
                throw new InvalidPluginExecutionException(
                    "A valid Complaint reference is required.");
            }

            return complaintReference;
        }
        // Ensures Complaint values required for issuance exist.
        private static void ValidateComplaintData(
                OptionSetValue effectiveSeverity,
                OptionSetValue customerTier,
                EntityReference customer)
            {
                if (effectiveSeverity == null)
                {
                    throw new InvalidPluginExecutionException(
                        "Effective Severity is required before " +
                        "issuing a voucher.");
                }

                if (customerTier == null)
                {
                    throw new InvalidPluginExecutionException(
                        "Customer Tier is required before " +
                        "issuing a voucher.");
                }

                if (customer == null)
                {
                    throw new InvalidPluginExecutionException(
                        "Customer is required before issuing a voucher.");
                }
            }

        // Finds the single ACTIVE voucher (Pending Approval or Issued) of the Complaint.

        private static Entity GetActiveVoucher(PluginContext ctx, Guid complaintId)

        {

            QueryExpression query = new QueryExpression("thsn_voucher");

            query.ColumnSet = new ColumnSet("statuscode", "thsn_vouchernumber");

            query.TopCount = 2;

            query.Criteria.AddCondition(

                "thsn_linkedcomplaint", ConditionOperator.Equal, complaintId);

            query.Criteria.AddCondition(

                "statecode", ConditionOperator.Equal, 0);   // 0 = Active (Pending Approval or Issued)

            EntityCollection result = ctx.SystemService.RetrieveMultiple(query);

            if (result.Entities.Count == 0)

            {

                throw new InvalidPluginExecutionException(

                    "No active voucher was found for this Complaint.");

            }

            if (result.Entities.Count > 1)

            {

                throw new InvalidPluginExecutionException(

                    "More than one active voucher was found for this Complaint. " +

                    "Contact the administrator.");

            }

            return result.Entities.First();

        }


        /// Returns the formatted name of a Choice value
        private static string GetChoiceLabel(
                Entity record,
                string attributeName,
                string displayName)
            {
                string label;

                if (!record.FormattedValues.TryGetValue(
                        attributeName,
                        out label) ||
                    string.IsNullOrWhiteSpace(label))
                {
                    throw new InvalidPluginExecutionException(
                        displayName +
                        " could not be determined.");
                }

                return label.Trim();
            }

            //  Maps Severity and Customer Tier to the exact Configuration key stored in Dataverse.
            private static string GetBandConfigurationKey(
                string severityName,
                string tierName)
            {
                string severity =
                    severityName.Trim().ToUpperInvariant();

                string tier =
                    tierName.Trim().ToUpperInvariant();

                if (severity == "MINOR")
                {
                    throw new InvalidPluginExecutionException(
                        "Minor-severity complaints are not eligible " +
                        "for a voucher.");
                }

                if (tier != "STANDARD" &&
                    tier != "PREMIUM")
                {
                    throw new InvalidPluginExecutionException(
                        "Customer Tier must be Standard or Premium.");
                }

                if (severity == "MODERATE" &&
                    tier == "STANDARD")
                {
                    return BusinessConstants.ConfigurationKey
                        .BandModerateStandard;
                }

                if (severity == "MODERATE" &&
                    tier == "PREMIUM")
                {
                    return BusinessConstants.ConfigurationKey
                        .BandModeratePremium;
                }

                if (severity == "MAJOR" &&
                    tier == "STANDARD")
                {
                    return BusinessConstants.ConfigurationKey
                        .BandMajorStandard;
                }

                if (severity == "MAJOR" &&
                    tier == "PREMIUM")
                {
                    return BusinessConstants.ConfigurationKey
                        .BandMajorPremium;
                }

                if (severity == "CRITICAL" &&
                    tier == "STANDARD")
                {
                    return BusinessConstants.ConfigurationKey
                        .BandCriticalStandard;
                }

                if (severity == "CRITICAL" &&
                    tier == "PREMIUM")
                {
                    return BusinessConstants.ConfigurationKey
                        .BandCriticalPremium;
                }

                throw new InvalidPluginExecutionException(
                    "No voucher band is configured for Severity '" +
                    severityName +
                    "' and Customer Tier '" +
                    tierName +
                    "'.");
            }

            // Calculates the configured amount and rounds it to the configured rounding step.
            private static decimal CalculateVoucherAmount(
                decimal minimumAmount,
                decimal maximumAmount,
                string selectionRule,
                decimal roundingStep)
            {
                if (minimumAmount < 0 ||
                    maximumAmount < minimumAmount)
                {
                    throw new InvalidPluginExecutionException(
                        "The configured voucher band is invalid.");
                }

                if (roundingStep <= 0)
                {
                    throw new InvalidPluginExecutionException(
                        "AMOUNT_ROUNDING_STEP must be greater than zero.");
                }

                decimal selectedAmount;

                switch (selectionRule.Trim().ToUpperInvariant())
                {
                    case "MIDPOINT":
                        selectedAmount =
                            (minimumAmount + maximumAmount) / 2m;
                        break;

                    default:
                        throw new InvalidPluginExecutionException(
                            "Unsupported amount-selection rule: " +
                            selectionRule + ".");
                }

                decimal roundedAmount =
                    Math.Round(
                        selectedAmount / roundingStep,
                        0,
                        MidpointRounding.AwayFromZero)
                    * roundingStep;

                return roundedAmount;
            }
        }
}