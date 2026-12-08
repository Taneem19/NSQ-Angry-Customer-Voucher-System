var thsn = thsn || {};
thsn.bpf = thsn.bpf || {};

// Complaint Status → Allowed Stage Mapping
thsn.bpf.statusToStageMap = {
    1: "Intake",                        // Draft
    642870003: "Intake",                // Info Requested
    642870001: "Severity & Eligibility",// Submitted
    642870002: "Supervisor Review",     // Under Review
    642870004: "Voucher Issuance",      // Approved
    642870005: "Closure"                // Rejected
};

// Form OnLoad
thsn.bpf.onLoad = function (executionContext) {

    var formContext = executionContext.getFormContext();

    if (!formContext.data || !formContext.data.process) {
        return;
    }

    // Register BPF validation
    formContext.data.process.addOnPreStageChange(
        thsn.bpf.onPreStageChange
    );

    console.log("Complaint BPF loaded.");
};

// B1 Validation
thsn.bpf.onPreStageChange = function (executionContext) {

    var formContext = executionContext.getFormContext();
    var eventArgs = executionContext.getEventArgs();

    var statusAttr =
        formContext.getAttribute("statuscode");

    if (!statusAttr) {
        return;
    }

    var statusValue =
        statusAttr.getValue();

    var allowedStage =
        thsn.bpf.statusToStageMap[statusValue];

    if (!allowedStage) {
        return;
    }

    var targetStage =
        eventArgs.getStage();

    if (!targetStage) {
        return;
    }

    var targetStageName =
        targetStage.getName();

    console.log(
        "Current Status:",
        statusValue,
        "Allowed Stage:",
        allowedStage,
        "Requested Stage:",
        targetStageName
    );

    if (targetStageName !== allowedStage) {

        eventArgs.preventDefault();

        Xrm.Navigation.openAlertDialog({
            title: "Invalid Stage",
            text:
                "The selected stage does not match the current Complaint Status."
        });
    }
};