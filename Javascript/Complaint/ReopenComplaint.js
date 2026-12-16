var ReopenComplaint = ReopenComplaint || {};

ReopenComplaint.execute = async function (primaryControl) {
    try {
        var formContext = primaryControl;

        var ComplaintId =  Xrm.Page.data.entity.getId();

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

        var errorResponse = await response.text();
        var errorMessage = "Unable to reopen the complaint.";

        try {
            var parsedError = JSON.parse(errorResponse);

            if (parsedError.error && parsedError.error.message) {
                errorMessage = parsedError.error.message;
            }
        }
        catch (parseError) {
            console.error("Error parsing API response:", errorResponse);
        }

        throw new Error(errorMessage);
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

    console.error("Reopen Complaint Error:", error);

    await Xrm.Navigation.openAlertDialog({
        title: "Unable to Reopen Complaint",
        text: error.message || "An unexpected error occurred.",
        confirmButtonLabel: "OK"
    });
    }
}