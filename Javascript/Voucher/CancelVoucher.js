// =====================================================================
// Cancel Voucher (command bar button, parameter: PrimaryControl)
// Calls the global Custom API thsn_CancelVoucher (VI-05, V6).
// =====================================================================
async function cancelVoucher(primaryControl) {
    try {
        // Step 1: Get the current Voucher form
        var formContext = primaryControl;
 
        if (!formContext || !formContext.data || !formContext.data.entity) {
            await Xrm.Navigation.openAlertDialog({ text: "Voucher form is not available." });
            return;
        }
 
        // Step 2: Get the current Voucher ID (without curly brackets)
        var voucherId = formContext.data.entity.getId();
 
        if (!voucherId) {
            await Xrm.Navigation.openAlertDialog({ text: "Unable to identify the current voucher." });
            return;
        }
 
        voucherId = voucherId.replace(/[{}]/g, "").trim();
 
        var guidPattern = /^[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}$/;
        if (!guidPattern.test(voucherId)) {
            await Xrm.Navigation.openAlertDialog({ text: "Invalid Voucher ID." });
            return;
        }
 
        // Step 3: Ask for the justification
        var justification = prompt("Enter cancellation justification:");
 
        if (justification === null) {
            return; // the user pressed Cancel
        }
 
        justification = justification.trim();
 
        if (justification === "") {
            await Xrm.Navigation.openAlertDialog({ text: "Cancellation justification is required." });
            return;
        }
 
        // Step 4: Request body (the names must match the Custom API parameters)
        var requestBody = {
            VoucherId: voucherId,
            Justification: justification
        };
 
        // Step 5: Global Custom API URL (the voucher id goes in the body)
        var clientUrl = Xrm.Utility.getGlobalContext().getClientUrl();
        var apiUrl = clientUrl + "/api/data/v9.2/thsn_CancelVoucher";
 
        // Step 6: Call the Custom API
        var response = await fetch(apiUrl, {
            method: "POST",
            headers: {
                "Accept": "application/json",
                "Content-Type": "application/json; charset=utf-8",
                "OData-MaxVersion": "4.0",
                "OData-Version": "4.0"
            },
            credentials: "same-origin",
            body: JSON.stringify(requestBody)
        });
 
        // Step 7: Read the response
        var responseText = await response.text();
        var result = {};
 
        if (responseText) {
            try {
                result = JSON.parse(responseText);
            } catch (e) {
                throw new Error("Unable to read the Custom API response.");
            }
        }
 
        // Step 8: Handle an API error (for example a plugin validation message)
        if (!response.ok) {
            var errorMessage = result.error && result.error.message
                ? result.error.message
                : "Voucher cancellation failed.";
            throw new Error(errorMessage);
        }
 
        // Step 9: Check the API result
        if (result.Success === false) {
            throw new Error(result.Message || "Voucher cancellation was unsuccessful.");
        }
 
        // Step 10: Show the success message
        await Xrm.Navigation.openAlertDialog({
            title: "Success",
            text: result.Message || "Voucher cancelled successfully."
        });
 
        // Step 11: Refresh the Voucher form
        await formContext.data.refresh(false);
    }
    catch (error) {
        await Xrm.Navigation.openErrorDialog({
            message: error.message || "An unexpected error occurred while cancelling the voucher."
        });
    }
}