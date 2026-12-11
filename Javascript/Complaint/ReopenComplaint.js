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
        var request = {
            ComplaintId: ComplaintId,
            Justification: Justification,

            getMetadata: function () {
                return {
                    boundParameter: null,
                    operationType: 0,
                    operationName: "thsn_ReopenComplaint",
                    parameterTypes: {
                        ComplaintId: {
                            typeName: "Edm.Guid",
                            structuralProperty: 1
                        },
                        Justification: {
                            typeName: "Edm.String",
                            structuralProperty: 1
                        }
                    }
                };
            }
        };
        debugger;
        alert("Request ComplaintId = " + request.ComplaintId);
        let response;

        try {
            response = await Xrm.WebApi.online.execute(request);
        }
        catch (ex) {
            alert("EXECUTE FAILED");
            alert(ex.message);
            throw ex;
        }

        if (!response.ok) {
            throw new Error("Failed to execute Reopen Complaint API.");
        }
        debugger;
        var result = await response.json();
        debugger;

        if (result.Success) {

            await Xrm.Navigation.openAlertDialog({
                text: result.Message || "Complaint reopened successfully."
            });
            Xrm.Navigation.openForm({
                entityName: "thsn_voucher",
                entityId: result.NewVoucherId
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