using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using Thsn.Plugins.Common;

namespace AngryCustomerVoucherRecoveryPlugins.Voucher
{
    public class TaskCompletionValidation : PluginBase
    {
        private const string Table = "task";
        private const int PreValidation = 10;

        private const string CustomerSatisfactionColumn =
            "thsn_customersatisfactiondis";

        private const int CompletedState = 1;

        protected override void Run()
        {
            if (!IsStep("Update", Table, PreValidation))
            {
                return;
            }

            if (Target == null)
            {
                Tracing.Trace("Target is null.");
                return;
            }

            // Check whether task is being completed
            if (!Target.Contains("statecode"))
            {
                return;
            }

            OptionSetValue state =
                Target.GetAttributeValue<OptionSetValue>(
                    "statecode");

            if (state == null)
            {
                return;
            }

            if (state.Value != CompletedState)
            {
                return;
            }

            Tracing.Trace("Task completion detected.");

            Entity taskRecord =
                SystemService.Retrieve(
                    Table,
                    Context.PrimaryEntityId,
                    new ColumnSet(
                        CustomerSatisfactionColumn));

            OptionSetValue satisfaction =
                taskRecord.GetAttributeValue<OptionSetValue>(
                    CustomerSatisfactionColumn);

            if (satisfaction == null)
            {
                Tracing.Trace(
                    "Customer Satisfaction is empty.");

                throw new InvalidPluginExecutionException(
                    "Customer Satisfaction must be recorded before completing the follow-up task.");
            }

            Tracing.Trace(
                "Customer Satisfaction found. Task completion allowed.");
        }
    }
}