async function checkVoucherHistoryWarning(executionContext) {

    try {

        var formContext = executionContext.getFormContext();

        var customer = formContext.getAttribute("thsn_customer").getValue();

        if (!customer) {

            formContext.ui.clearFormNotification(
                "VoucherHistoryWarning"
            );

            return;
        }

        var customerId =
            customer[0].id.replace("{", "").replace("}", "");

        var windowMonths =
            parseInt(await getConfigValue("HISTORY_WINDOW_MONTHS"));

        var maxVouchers =
            parseInt(await getConfigValue("MAX_VOUCHERS_IN_WINDOW"));

        var fromDate = new Date();

        fromDate.setMonth(
            fromDate.getMonth() - windowMonths
        );

        var dateString = fromDate.toISOString();

        var fetchXml =
            "?fetchXml=" +
            "<fetch aggregate='true'>" +
            " <entity name='thsn_voucher'>" +
            "  <attribute name='thsn_voucherid' alias='vouchercount' aggregate='count' />" +
            "  <filter>" +
            "   <condition attribute='thsn_customer' operator='eq' value='" + customerId + "' />" +
            "   <condition attribute='createdon' operator='on-or-after' value='" + dateString + "' />" +
            "   <condition attribute='statuscode' operator='in'>" +
            "      <value>642870001</value>" +
            "      <value>642870003</value>" +
            "      <value>2</value>" +
            "   </condition>" +
            "  </filter>" +
            " </entity>" +
            "</fetch>";

        var result =
            await Xrm.WebApi.retrieveMultipleRecords(
                "thsn_voucher",
                fetchXml
            );

        var count =
            parseInt(result.entities[0].vouchercount || "0");

        if (count > maxVouchers) {

            formContext.ui.setFormNotification(
                "Warning: Customer has received " +
                count +
                " vouchers in the last " +
                windowMonths +
                " months. Supervisor decision should be justified.",
                "WARNING",
                "VoucherHistoryWarning"
            );

        } else {

            formContext.ui.clearFormNotification(
                "VoucherHistoryWarning"
            );
        }

    }
    catch (error) {

        alert(error.message);
    }
}
async function getConfigValue(configKey) {

    var result = await Xrm.WebApi.retrieveMultipleRecords(
        "thsn_configuration",
        "?$select=thsn_minvalue&$filter=thsn_configkey eq '" + configKey + "'"
    );

    if (result.entities.length === 0) {
        throw new Error("Configuration not found: " + configKey);
    }

    return result.entities[0].thsn_minvalue;
}
