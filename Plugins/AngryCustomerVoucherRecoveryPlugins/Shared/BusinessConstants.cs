namespace Thsn.Plugins.Shared
{
    public static class BusinessConstants
    {
        public static class VoucherStatusReason
        {
            public const int PendingApproval = 1;
            public const int Cancelled = 2;
            public const int Issued = 642870001;
            public const int Rejected = 642870002;
            public const int Expired = 642870003;
        }
        public static class ComplaintStatusReason

        {
            public const int Approved = 642870004;   
        }

        public static class ComplaintEventType
        {
            public const int Submitted = 642870000;
            public const int Approved = 642870001;
            public const int Rejected = 642870002;
            public const int SentBack = 642870003;
            public const int VoucherIssued = 642870004;
            public const int VoucherCancelled = 642870005;
            public const int Reopened = 642870006;
            public const int Closed = 642870007;
        }
        
        /// Choice values used by Complaint Event -From Status and To Status columns.
        public static class ComplaintEventStatus
        {
            public const int Submitted = 642870000;
            public const int UnderReview = 642870001;
            public const int PendingApproval = 642870002;
            public const int Approved = 642870003;
            public const int Closed = 642870004;
            public const int Draft = 642870005;
            public const int Rejected = 642870006;
            public const int InfoRequested = 642870007;
            public const int Issued = 642870008;
        }
        // Exact Config Key values stored in the Configuration table
        public static class ConfigurationKey
        {
            // General voucher policies
            public const string VoucherValidityDays =
                "VOUCHER_VALIDITY_DAYS";

            public const string AmountSelectionRule =
                "AMOUNT_SELECTION_RULE";

            public const string AmountRoundingStep =
                "AMOUNT_ROUNDING_STEP";

            // Minor voucher bands
            public const string BandMinorStandard =
                "BAND_MINOR_STANDARD";

            public const string BandMinorPremium =
                "BAND_MINOR_PREMIUM";

            // Moderate voucher bands
            public const string BandModerateStandard =
                "BAND_MODERATE_STANDARD";

            public const string BandModeratePremium =
                "BAND_MODERATE_PREMIUM";

            // Major voucher bands
            public const string BandMajorStandard =
                "BAND_MAJOR_STANDARD";

            public const string BandMajorPremium =
                "BAND_MAJOR_PREMIUM";

            // Critical voucher bands
            public const string BandCriticalStandard =
                "BAND_CRITICAL_STANDARD";

            public const string BandCriticalPremium =
                "BAND_CRITICAL_PREMIUM";
        }
    }
}