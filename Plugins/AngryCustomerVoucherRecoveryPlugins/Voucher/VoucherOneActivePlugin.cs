using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Query;
using Thsn.Plugins.Common;


namespace AngryCustomerVoucherRecoveryPlugins.Voucher
{
        // A complaint can have at most one active voucher.
        public class VoucherOneActivePlugin : PluginBase
        {
            protected override void Run()
            {
                if (Target == null)
                    return;

                if (!Target.Contains("thsn_linkedcomplaint"))
                    return;

                EntityReference complaint =
                    Target.GetAttributeValue<EntityReference>("thsn_linkedcomplaint");

                if (complaint == null)
                    return;

                // Find vouchers linked to the same complaint
                QueryExpression query =
                    new QueryExpression("thsn_voucher");

                query.ColumnSet =
                    new ColumnSet("statuscode");

                query.Criteria.AddCondition(
                    "thsn_linkedcomplaint",
                    ConditionOperator.Equal,
                    complaint.Id);

                EntityCollection vouchers =
                    Service.RetrieveMultiple(query);

                foreach (Entity existingVoucher in vouchers.Entities)
                {
                    if (existingVoucher.Id == Target.Id)
                        continue;

                    OptionSetValue status =
                        existingVoucher.GetAttributeValue<OptionSetValue>("statuscode");

                    if (status == null)
                        continue;

                    int statusValue = status.Value;

                    if (statusValue == 1 ||
                        statusValue == 642870001)
                    {
                        throw new InvalidPluginExecutionException(
                            "An active voucher already exists for this complaint.");
                    }
                }
            }
        }
    }