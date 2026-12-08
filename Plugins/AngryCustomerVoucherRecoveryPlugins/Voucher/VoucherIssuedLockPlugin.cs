using Microsoft.Xrm.Sdk;
using System;
using System.Linq;
using Thsn.Plugins.Common;

namespace AngryCustomerVoucherRecoveryPlugins.Voucher
{
        // Amount and Linked Complaint cannot be edited once voucher is Issued.
        public class VoucherIssuedLockPlugin : PluginBase
        {
            protected override void Run(PluginContext ctx)
            {
                if (!ctx.IsStep("Update", "thsn_voucher", 10))
                    return;

                if (ctx.Target == null)
                    return;

                Entity existingVoucher =
                    ctx.Service.Retrieve(
                        "thsn_voucher",
                        ctx.Target.Id,
                        new Microsoft.Xrm.Sdk.Query.ColumnSet("statuscode"));

                OptionSetValue status =
                    existingVoucher.GetAttributeValue<OptionSetValue>("statuscode");

                if (status == null)
                    return;

                if (status.Value == 642870001)
                {
                    bool amountChanged =
                        ctx.Target.Contains("thsn_voucheramount");

                    bool complaintChanged =
                        ctx.Target.Contains("thsn_linkedcomplaint");

                    if (amountChanged || complaintChanged)
                    {
                        throw new InvalidPluginExecutionException(
                            "Voucher Amount and Linked Complaint cannot be modified after the voucher is Issued.");
                    }
                }
            }
        }
    }
