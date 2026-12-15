async function cancelVoucher(primaryControl) {

    try {

        // Step 1: Get current Voucher form
        var formContext = primaryControl;

        if (!formContext ||
            !formContext.data ||
            !formContext.data.entity) {

            await Xrm.Navigation.openAlertDialog({
                text: "Voucher form is not available."
            });

            return;
        }

        // Step 2: Get current Voucher ID
        var voucherId = formContext.data.entity.getId();

        if (!voucherId) {

            await Xrm.Navigation.openAlertDialog({
                text: "Unable to identify the current voucher."
            });

            return;
        }

        // Remove curly brackets
        voucherId = voucherId.replace(/[{}]/g, "").trim();

        // Validate GUID format
        var guidPattern =
            /^[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}$/;

        if (!guidPattern.test(voucherId)) {

            await Xrm.Navigation.openAlertDialog({
                text: "Invalid Voucher ID."
            });

            return;
        }

        console.log("Voucher ID:", voucherId);

        // Step 3: Ask for justification
        var justification = prompt(
            "Enter cancellation justification:"
        );

        if (justification === null) {
            return;
        }

        justification = justification.trim();

        if (justification === "") {

            await Xrm.Navigation.openAlertDialog({
                text: "Cancellation justification is required."
            });

            return;
        }

        // Step 4: Prepare request body
        var requestBody = {

            VoucherId: voucherId,

            Justification: justification
        };

        // Step 5: Get environment URL dynamically
        var clientUrl =
            Xrm.Utility.getGlobalContext().getClientUrl();

        // Step 6: Build Entity-bound Custom API URL
        var apiUrl =
            clientUrl +
            "/api/data/v9.0/thsn_vouchers(" +
            voucherId +
            ")/Microsoft.Dynamics.CRM.thsn_CancelVoucher";

        console.log("Calling Cancel Voucher API");
        console.log("API URL:", apiUrl);
        console.log("VoucherId:", requestBody.VoucherId);
	    debugger;

        // Step 7: Execute Custom API using fetch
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

        console.log("HTTP Status:", response.status);

        // Step 8: Read response
        var responseText = await response.text();

        var result = {};

        if (responseText) {

            try {
                result = JSON.parse(responseText);
            }
            catch (e) {
                throw new Error(
                    "Unable to read the Custom API response."
                );
            }
        }

        // Step 9: Handle API error
        if (!response.ok) {

            var errorMessage =
                result.error && result.error.message
                    ? result.error.message
                    : "Voucher cancellation failed.";

            throw new Error(errorMessage);
        }

        // Step 10: Check API result
        if (result.Success === false) {

            throw new Error(
                result.Message ||
                "Voucher cancellation was unsuccessful."
            );
        }

        // Step 11: Show success message
        await Xrm.Navigation.openAlertDialog({

            title: "Success",

            text:
                result.Message ||
                "Voucher cancelled successfully."
        });

        // Step 12: Refresh Voucher form
        await formContext.data.refresh(false);

    }
    catch (error) {

        console.error("CancelVoucher Error:", error);

        await Xrm.Navigation.openErrorDialog({

            message:
                error.message ||
                "An unexpected error occurred while cancelling the voucher."
        });
    }
}