var ReopenComplaint = ReopenComplaint || {};

ReopenComplaint.execute = async function (primaryControl) {
    try {
        var formContext = primaryControl;

        var ComplaintId = ComplaintId = Xrm.Page.data.entity.getId();

        if (!ComplaintId) {
            await Xrm.Navigation.openAlertDialog({
                text: "Please save the complaint before reopening."
            });
            return;
        }

        ComplaintId = ComplaintId.replace("{", "").replace("}", "");

        var Justification = prompt("Enter reopening Justification:");

        if (Justification === null) {
            return;
        }

        Justification = Justification.trim();

        if (Justification.length === 0) {
            await Xrm.Navigation.openAlertDialog({
                text: "Justification is required."
            });
            return;
        }
        alert("ComplaintId = " + ComplaintId);
        debugger;
        var requestBody = {
            ComplaintId: ComplaintId,
            Justification: Justification
        };

        var response = await fetch(
            Xrm.Utility.getGlobalContext().getClientUrl() +
            "/api/data/v9.0/thsn_ReopenComplaint",
            {
                method: "POST",
                headers: {
                    "Accept": "application/json",
                    "Content-Type": "application/json; charset=utf-8",
                    "OData-MaxVersion": "4.0",
                    "OData-Version": "4.0"
                },
                body: JSON.stringify(requestBody)
            });

        if (!response.ok) {
            throw new Error(await response.text());
        }

        var result = await response.json();

        if (result.Success) {

            await Xrm.Navigation.openAlertDialog({
                text: result.Message || "Complaint reopened successfully."
            });
            formContext.data.refresh(false);
        }
        else {

            await Xrm.Navigation.openAlertDialog({
                text: result.Message || "Reopen failed."
            });
        }
    }
    catch (error) {

        await Xrm.Navigation.openErrorDialog({
            message: error.message
        });
    }
};