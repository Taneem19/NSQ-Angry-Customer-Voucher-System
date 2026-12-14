function cancelVoucher(primaryControl) {

    var formContext = primaryControl;

    // Ask for cancellation justification
    var justification = prompt(
        "Enter cancellation justification:"
    );

    if (!justification ||
        justification.trim() === "") {

        Xrm.Navigation.openAlertDialog({
            text: "Cancellation justification is required."
        });

        return;
    }

    // Get linked complaint
    var complaintLookup =
        formContext.getAttribute(
            "thsn_linkedcomplaint"
        ).getValue();

    if (!complaintLookup ||
        complaintLookup.length === 0) {

        Xrm.Navigation.openAlertDialog({
            text: "No linked complaint found."
        });

        return;
    }

    var complaintId =
        complaintLookup[0].id
            .replace("{", "")
            .replace("}", "");

    var request = {

        ComplaintId: complaintId,

        Justification: justification,

        getMetadata: function () {

            return {
                boundParameter: null,
                operationType: 0,
                operationName: "thsn_CancelVoucher",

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

    Xrm.WebApi.online.execute(request)

        .then(function (response) {

            if (response.ok) {

                Xrm.Navigation.openAlertDialog({
                    text:
                        "Voucher cancelled successfully."
                });

                formContext.data.refresh();
            }
        })

        .catch(function (error) {

            Xrm.Navigation.openErrorDialog({
                message:
                    error.message
            });
        });
}