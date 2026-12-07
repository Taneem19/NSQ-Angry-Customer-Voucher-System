// Create namespace
var thsn = thsn || {};
thsn.bpf = thsn.bpf || {};

/*
 * Status to BPF Stage Mapping
 *
 * Maps Complaint Status values to the corresponding
 * Business Process Flow stages.
 */
thsn.bpf.statusToStageMap = {

    // Draft
    1: "Intake",

    // Info Requested
    642870003: "Intake",

    // Submitted
    642870001: "Severity & Eligibility",

    // Under Review
    642870002: "Supervisor Review",

    // Approved
    642870004: "Voucher Issuance",

    // Rejected
    642870005: "Closure"
};

/*
 * Form OnLoad Event
 *
 * Registers the BPF pre-stage validation event
 * and synchronizes the BPF stage with the current
 * Complaint Status.
 */
thsn.bpf.onLoad = function (executionContext) {

    var formContext = executionContext.getFormContext();

    if (formContext.data && formContext.data.process) {

        // Register stage change validation
        formContext.data.process.addOnPreStageChange(
            thsn.bpf.onPreStageChange
        );

        // Synchronize BPF stage with complaint status
        thsn.bpf.syncStage(formContext);
    }
};

/*
 * Synchronize BPF Stage
 *
 * Automatically moves the Business Process Flow
 * to the stage that matches the current Complaint Status.
 *
 * Example:
 * Submitted -> Severity & Eligibility
 * Approved -> Voucher Issuance
 */
thsn.bpf.syncStage = function (formContext) {

    var statusAttr = formContext.getAttribute("statuscode");

    if (!statusAttr) {
        return;
    }

    var statusValue = statusAttr.getValue();

    var expectedStage =
        thsn.bpf.statusToStageMap[statusValue];

    // Exit if status is not mapped
    if (!expectedStage) {
        return;
    }

    var process = formContext.data.process;
    var activeStage = process.getActiveStage();

    // No action required if already on correct stage
    if (
        activeStage &&
        activeStage.getName() === expectedStage
    ) {
        return;
    }

    // Retrieve all stages in the active process
    process.getActiveProcess(function (activeProcess) {

        if (!activeProcess) {
            return;
        }

        var stages = activeProcess.getStages();

        stages.forEach(function (stage) {

            // Move BPF to the stage corresponding
            // to the current Complaint Status
            if (stage.getName() === expectedStage) {

                process.setActiveStage(
                    stage.getId(),
                    function () { }
                );
            }
        });
    });
};

/*
 * Validation B1
 *
 * Prevents the user from moving the process bar
 * to a stage that does not match the Complaint Status.
 *
 * Example:
 * Draft -> User cannot jump directly
 * to Voucher Issuance or Closure.
 */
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

    // Exit if status is not mapped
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

    /*
     * Block navigation when selected stage
     * does not match the current Complaint Status.
     */
    if (targetStageName !== allowedStage) {

        eventArgs.preventDefault();

        Xrm.Navigation.openAlertDialog({
            title: "Invalid Stage",
            text:
                "The selected stage does not match the current Complaint Status."
        });
    }
};