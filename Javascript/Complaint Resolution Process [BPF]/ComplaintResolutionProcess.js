// =====================================================================
// Complaint Resolution Process (BPF) - B1
// The process bar must always match the complaint status.
// =====================================================================
var thsn = thsn || {};
thsn.bpf = thsn.bpf || {};
 
// ---- Settings ----
thsn.bpf.CLOSED_STATUS = 642870010;      
thsn.bpf.MAX_MOVES = 6;          // safety limit so the script can never loop forever
thsn.bpf.autoMoving = false;     // true while the script itself moves the bar
 
// Complaint status -> stage name (names must match the BPF exactly)
thsn.bpf.statusToStage = {
    1: "Intake",                         // Draft
    642870003: "Intake",                 // Info Requested
    642870001: "Severity & Eligibility", // Submitted
    642870002: "Supervisor Review",      // Under Review
    642870004: "Voucher Issuance",       // Approved
    642870008: "Closure"                 // Rejected
};
if (thsn.bpf.CLOSED_STATUS > 0) {
    thsn.bpf.statusToStage[thsn.bpf.CLOSED_STATUS] = "Closure";   // Closed
}
 
// Returns the stage that matches the current status (a new record counts as Draft)
thsn.bpf.getAllowedStage = function (formContext) {
    var statusAttribute = formContext.getAttribute("statuscode");
    if (!statusAttribute) { return null; }
 
    var status = statusAttribute.getValue();
    if (status === null) { status = 1; }
 
    return thsn.bpf.statusToStage[status] || null;
};
 
// Moves the bar one stage at a time until it shows the wanted stage
thsn.bpf.moveToStage = function (formContext, targetName, movesDone) {
    var process = formContext.data.process;
    var activeStage = process.getActiveStage();
 
    // Stop when there is no stage, we are already there, or we moved too often
    if (!activeStage || activeStage.getName() === targetName || movesDone >= thsn.bpf.MAX_MOVES) {
        thsn.bpf.autoMoving = false;
        return;
    }
 
    // Position of the current and the wanted stage on this path
    var names = [];
    process.getActivePath().forEach(function (stage) { names.push(stage.getName()); });
    var from = names.indexOf(activeStage.getName());
    var to = names.indexOf(targetName);
 
    if (to === -1) {                       // the wanted stage is not on this path
        thsn.bpf.autoMoving = false;
        return;
    }
 
    thsn.bpf.autoMoving = true;
 
    var afterMove = function (result) {
        if (result !== "success") {        // could not move (for example a read-only record)
            thsn.bpf.autoMoving = false;
            return;
        }
        thsn.bpf.moveToStage(formContext, targetName, movesDone + 1);
    };
 
    if (to > from) {
        process.moveNext(afterMove);
    } else {
        process.movePrevious(afterMove);
    }
};
 
// Puts the bar on the stage that matches the status
thsn.bpf.syncStage = function (formContext, tries) {
    var process = formContext.data.process;
    if (!process) { return; }
 
   

    console.log("BPF sync:",
    "status =", formContext.getAttribute("statuscode").getValue(),
    "| allowed =", thsn.bpf.getAllowedStage(formContext),
    "| formType =", formContext.ui.getFormType(),
    "| bpfStatus =", formContext.data.process.getStatus());
    
 
    // The bar may not be loaded yet, so try again shortly
    if (!process.getActiveStage()) {
        if (tries < 5) {
            setTimeout(function () { thsn.bpf.syncStage(formContext, tries + 1); }, 800);
        }
        return;
    }
 
     // A finished process (Finish was clicked on Closure) must be reactivated first,
    // for example when a rejected complaint is reopened
    if (process.getStatus() === "finished") {
        process.setStatus("active", function (result) {
            if (result === "success") {
                thsn.bpf.syncStage(formContext, 0);
            }
        });
        return;
    }
 
    // An aborted process is left alone
    if (process.getStatus() !== "active") { return; }
 
    // Move the bar to the stage that matches the status
    var allowedStage = thsn.bpf.getAllowedStage(formContext);
    if (allowedStage) {
        thsn.bpf.moveToStage(formContext, allowedStage, 0);
    }
};

 
// Form OnLoad
thsn.bpf.onLoad = function (executionContext) {
    var formContext = executionContext.getFormContext();
 
    if (!formContext.data || !formContext.data.process) {
        return;
    }
 
    // Block moves that do not match the status
    formContext.data.process.addOnPreStageChange(thsn.bpf.onPreStageChange);
 
    // Follow the status now, and again after every save
    // (plugins change the status on the server after Submit and after decisions)
    thsn.bpf.syncStage(formContext, 0);
    formContext.data.entity.addOnPostSave(function () {
        thsn.bpf.syncStage(formContext, 0);
    });

    // Also follow the status when the form data is refreshed
    // (Deactivate, Reopen, or a refresh after a plugin or API changed the record)
    formContext.data.addOnLoad(function () {
        thsn.bpf.syncStage(formContext, 0);
    });
};
 
// B1 validation: the bar cannot be moved to a stage that does not match the status
thsn.bpf.onPreStageChange = function (executionContext) {
    // Our own automatic moves are always allowed
    if (thsn.bpf.autoMoving) { return; }
 
    var eventArgs = executionContext.getEventArgs();
    var formContext = executionContext.getFormContext();
 
    var allowedName = thsn.bpf.getAllowedStage(formContext);
    if (!allowedName) { return; }
 
    var targetName = eventArgs.getStage().getName();
 
    // Stage names of the current path, in order
    var names = [];
    formContext.data.process.getActivePath().forEach(function (stage) {
        names.push(stage.getName());
    });
 
    var targetIndex = names.indexOf(targetName);
    var allowedIndex = names.indexOf(allowedName);
 
    // Unknown stage, or not going past the allowed stage: let it move
    if (targetIndex === -1 || allowedIndex === -1 || targetIndex <= allowedIndex) { return; }
 
    eventArgs.preventDefault();
    Xrm.Navigation.openAlertDialog({
        title: "Invalid Stage",
        text: "The complaint status does not allow moving to " + targetName + "."
    });
};
