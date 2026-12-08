using Microsoft.Xrm.Sdk;
using System.Collections.Generic;

namespace THSN.AngryCustomerRecoveryVoucherSystem.Shared
{
    public enum ComplaintStatus
    {
        Draft = 1,
        Submitted = 642870001,
        UnderReview = 642870002,
        InfoRequested = 642870003,
        Approved = 642870004,
        Rejected = 642870005,
        Closed = 2
    }

    public static class ComplaintStateMachine
    {
        private static readonly Dictionary<ComplaintStatus, List<ComplaintStatus>>
            AllowedTransitions =
                new Dictionary<ComplaintStatus, List<ComplaintStatus>>
                {
                    {
                        ComplaintStatus.Draft,
                        new List<ComplaintStatus>
                        {
                            ComplaintStatus.Submitted
                        }
                    },

                    {
                        ComplaintStatus.Submitted,
                        new List<ComplaintStatus>
                        {
                            ComplaintStatus.Closed,
                            ComplaintStatus.UnderReview
                        }
                    },

                    {
                        ComplaintStatus.UnderReview,
                        new List<ComplaintStatus>
                        {
                            ComplaintStatus.Approved,
                            ComplaintStatus.Rejected,
                            ComplaintStatus.InfoRequested
                        }
                    },

                    {
                        ComplaintStatus.InfoRequested,
                        new List<ComplaintStatus>
                        {
                            ComplaintStatus.UnderReview
                        }
                    },

                    {
                        ComplaintStatus.Approved,
                        new List<ComplaintStatus>
                        {
                            ComplaintStatus.Closed
                        }
                    },

                    {
                        ComplaintStatus.Rejected,
                        new List<ComplaintStatus>
                        {
                            ComplaintStatus.Closed
                        }
                    },

                    {
                        ComplaintStatus.Closed,
                        new List<ComplaintStatus>
                        {
                            ComplaintStatus.UnderReview
                        }
                    }
                };

        public static bool IsAllowed(
            ComplaintStatus fromStatus,
            ComplaintStatus toStatus)
        {
            return AllowedTransitions.ContainsKey(fromStatus)
                   && AllowedTransitions[fromStatus].Contains(toStatus);
        }

        public static void ValidateTransition(
            ComplaintStatus fromStatus,
            ComplaintStatus toStatus)
        {
            if (!IsAllowed(fromStatus, toStatus))
            {
                throw new InvalidPluginExecutionException(
                    $"Transition from '{fromStatus}' to '{toStatus}' is not allowed.");
            }
        }

        public static List<ComplaintStatus> GetAllowedTransitions(
            ComplaintStatus currentStatus)
        {
            if (!AllowedTransitions.ContainsKey(currentStatus))
            {
                return new List<ComplaintStatus>();
            }

            return AllowedTransitions[currentStatus];
        }
    }
}

/*
USAGE EXAMPLES

1. Submit Complaint
Current: Draft
Next: Submitted

ComplaintStateMachine.ValidateTransition(
    ComplaintStatus.Draft,
    ComplaintStatus.Submitted);

------------------------------------------------

2. Supervisor Approves Complaint
Current: UnderReview
Next: Approved

ComplaintStateMachine.ValidateTransition(
    ComplaintStatus.UnderReview,
    ComplaintStatus.Approved);

------------------------------------------------

3. Supervisor Rejects Complaint
Current: UnderReview
Next: Rejected

ComplaintStateMachine.ValidateTransition(
    ComplaintStatus.UnderReview,
    ComplaintStatus.Rejected);

------------------------------------------------

4. Supervisor Sends Back Complaint
Current: UnderReview
Next: InfoRequested

ComplaintStateMachine.ValidateTransition(
    ComplaintStatus.UnderReview,
    ComplaintStatus.InfoRequested);

------------------------------------------------

5. Executive Resubmits Complaint
Current: InfoRequested
Next: UnderReview

ComplaintStateMachine.ValidateTransition(
    ComplaintStatus.InfoRequested,
    ComplaintStatus.UnderReview);

------------------------------------------------

6. Reopen Complaint

Current: Closed
Next: UnderReview

ComplaintStateMachine.ValidateTransition(
    ComplaintStatus.Closed,
    ComplaintStatus.UnderReview);

------------------------------------------------

If transition is invalid, an
InvalidPluginExecutionException is thrown.

Example:

Draft -> Approved ❌
Closed -> Approved ❌
InfoRequested -> Closed ❌
Approved -> UnderReview ❌

Only transitions listed in TDD 4.2.2 are allowed.
*/