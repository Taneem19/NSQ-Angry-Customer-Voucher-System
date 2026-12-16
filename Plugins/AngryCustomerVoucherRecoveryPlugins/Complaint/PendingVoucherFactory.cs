using AngryCustomerVoucherRecoveryPlugins.Shared;
using Microsoft.Xrm.Sdk;
using System.Security.Policy;
using Thsn.Plugins.Shared;

namespace AngryCustomerVoucherRecoveryPlugins.Complaint
{
    public static class PendingVoucherFactory
    {
        // Voucher severity values (thsn_severityapplied on the voucher)
        private const int VMinor = 4000;
        private const int VModerate = 4001;
        private const int VMajor = 4002;
        private const int VCritical = 4003;

        // Voucher status: Pending Approval (TODO: confirm the real value)
        private const int PendingApproval = 1;

        public static Entity Create(Entity complaint, int severity)
        {
            Entity voucher = new Entity("thsn_voucher");

            // Link back to the complaint
            voucher["thsn_linkedcomplaint"] = complaint.ToEntityReference();

            // Customer 
            EntityReference customer = complaint.GetAttributeValue<EntityReference>("thsn_customer");
            if (customer != null)
                voucher["thsn_customer"] = customer;

            // Severity (voucher has its own choice values)
            voucher["thsn_severityapplied"] =
                new OptionSetValue(ToVoucherSeverity(severity));

            // Incident type used for the RP-02 chart
            OptionSetValue incident = complaint.GetAttributeValue<OptionSetValue>("thsn_incidenttype");
            if (incident != null)
                voucher["thsn_incidenttypeapplied"] = new OptionSetValue(incident.Value);

            // Customer tier used for the amount band
            OptionSetValue tier = complaint.GetAttributeValue<OptionSetValue>("thsn_customertier");
            if (tier != null)
                voucher["thsn_tierapplied"] = new OptionSetValue(tier.Value);

            // Pending Approval (remove this line if it is already the default status)
            voucher["statuscode"] = new OptionSetValue(PendingApproval);

            return voucher;
        }

        // Complaint severity value -> Voucher severity value
        private static int ToVoucherSeverity(int complaintSeverity)
        {
            if (complaintSeverity == SeverityCalculator.Minor) return VMinor;
            if (complaintSeverity == SeverityCalculator.Moderate) return VModerate;
            if (complaintSeverity == SeverityCalculator.Major) return VMajor;
            if (complaintSeverity == SeverityCalculator.Critical) return VCritical;

            throw new InvalidPluginExecutionException(
                "Unknown severity value: " + complaintSeverity);
        }
    }
}
