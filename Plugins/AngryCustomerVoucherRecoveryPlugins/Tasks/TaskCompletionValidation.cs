using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using System;
using Thsn.Plugins.Common;

namespace AngryCustomerVoucherRecoveryPlugins.Task
{
    public class TaskCompletionValidation : PluginBase
    {
        private const string Table = "task";
        private const int PreValidation = 10;

        private const string CustomerSatisfactionColumn =
            "thsn_customersatisfactiondis";

        private const int CompletedState = 1;

        protected override void Run(PluginContext ctx)
        {
            try
            {
                ctx.Tracing.Trace(
                    "FU-02 Task Completion Validation Started.");

                // Validate plugin step
                if (!ctx.IsStep("Update", Table, PreValidation))
                {
                    ctx.Tracing.Trace(
                        "Not a valid Task Update PreValidation step.");
                    return;
                }

                // Null check
                if (ctx.Target == null)
                {
                    ctx.Tracing.Trace("Target is null.");
                    return;
                }

                // Check if statecode is being updated
                if (!ctx.Target.Contains("statecode"))
                {
                    ctx.Tracing.Trace(
                        "Statecode not present. Validation skipped.");
                    return;
                }

                OptionSetValue state =
                    ctx.Target.GetAttributeValue<OptionSetValue>(
                        "statecode");

                if (state == null)
                {
                    ctx.Tracing.Trace(
                        "Statecode is null.");
                    return;
                }

                // Task is not being completed
                if (state.Value != CompletedState)
                {
                    ctx.Tracing.Trace(
                        "Task is not being completed. Validation skipped.");
                    return;
                }

                ctx.Tracing.Trace(
                    "Task completion detected.");

                // Retrieve latest task data
                Entity taskRecord =
                    ctx.SystemService.Retrieve(
                        Table,
                        ctx.Context.PrimaryEntityId,
                        new ColumnSet(
                            CustomerSatisfactionColumn));

                if (taskRecord == null)
                {
                        ctx.Tracing.Trace(
                        "Task record not found.");

                    throw new InvalidPluginExecutionException(
                        "Unable to validate task completion.");
                }

                OptionSetValue satisfaction =
                    taskRecord.GetAttributeValue<OptionSetValue>(
                        CustomerSatisfactionColumn);

                if (satisfaction == null)
                {
                        ctx.Tracing.Trace(
                        "Customer Satisfaction is empty.");

                    throw new InvalidPluginExecutionException(
                        "Customer Satisfaction must be recorded before completing the follow-up task.");
                }

                ctx.Tracing.Trace(
                    $"Customer Satisfaction found. Value: {satisfaction.Value}");

                ctx.Tracing.Trace(
                    "Task completion validation passed.");
            }
            catch (InvalidPluginExecutionException)
            {
                // Business validation exceptions
                throw;
            }
            catch (Exception ex)
            {
                ctx.Tracing.Trace(
                    $"Unexpected error in TaskCompletionValidation: {ex}");

                throw new InvalidPluginExecutionException(
                    "An unexpected error occurred while validating task completion.");
            }
        }
    }
}