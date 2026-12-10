using Microsoft.Xrm.Sdk;
using Thsn.Plugins.Shared;

namespace AngryCustomerVoucherRecoveryPlugins.Complaint
{
    // C5: Annex A severity (TDD 1.1, BRD SV-01, SV-02). Pure logic: values in, severity out.
    public static class SeverityCalculator
    {
        
        public const int Minor = 4000;
        public const int Moderate = 4001;
        public const int Major = 4002;
        public const int Critical = 4003    ;

        private const int IncidentDelay = 642870000;
        private const int IncidentCancellation = 642870001;
        private const int AlternateYes = 1;           

        // Configuration keys (TDD 7.2).
        private const string KeyModerateMin = "DELAY_MODERATE_MIN_HOURS";
        private const string KeyMajorAbove = "DELAY_MAJOR_ABOVE_HOURS";
        private const string KeyCancelWithAlternate = "CANCEL_WITH_ALTERNATE_SEVERITY";
        private const string KeyCancelNoAlternate = "CANCEL_NO_ALTERNATE_SEVERITY";

        public static int Calculate(ConfigReader config, int? incidentType, decimal? delayHours, bool? alternateFlight)
        {
            if (incidentType == null)
                throw new InvalidPluginExecutionException("Incident Type is required to calculate the severity.");

            if (incidentType.Value == IncidentDelay)
            {
                if (delayHours == null)
                    throw new InvalidPluginExecutionException("Delay Duration is required for a flight delay.");

                var moderateMin = config.GetNumber(KeyModerateMin);   // 2
                var majorAbove = config.GetNumber(KeyMajorAbove);     // 4

                if (delayHours.Value < moderateMin) return Minor;       // under 2
                if (delayHours.Value <= majorAbove) return Moderate;    // 2 to 4 inclusive
                return Major;                                           // over 4
            }

            if (incidentType.Value == IncidentCancellation)
            {
                if (alternateFlight == null)
                    throw new InvalidPluginExecutionException(
                        "Alternate Flight Offered Within 24 Hours is required for a cancellation.");

                var key = alternateFlight.Value ? KeyCancelWithAlternate : KeyCancelNoAlternate;
                return ToSeverity(config.GetText(key), key);
            }

            throw new InvalidPluginExecutionException("This Incident Type is not supported for severity.");
        }

        // Configuration stores the severity as text; turn it into the choice value.
        private static int ToSeverity(string text, string key)
        {
            switch (text.ToLowerInvariant())
            {
                case "minor": return Minor;
                case "moderate": return Moderate;
                case "major": return Major;
                case "critical": return Critical;
                default:
                    throw new InvalidPluginExecutionException(
                        "Configuration setting " + key + " has an unknown severity \"" + text + "\".");
            }
        }
    }
}
