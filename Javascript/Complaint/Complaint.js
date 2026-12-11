//Implemented validation for Complaint Date cannot be in the future - CM-02,5.1
function validateComplaintDate(executionContext) {
  var formContext = executionContext.getFormContext();

  var complaintDate = formContext.getAttribute("thsn_complaintdate").getValue();

  if (complaintDate == null) {
    return;
  }

  var today = new Date();

  today.setHours(0, 0, 0, 0);
  complaintDate.setHours(0, 0, 0, 0);

  if (complaintDate > today) {
    formContext
      .getControl("thsn_complaintdate")
      .setNotification("Complaint Date cannot be in the future.", "FutureDate");
  } else {
    formContext
      .getControl("thsn_complaintdate")
      .clearNotification("FutureDate");
  }
}

// =====================================================================
// Covers: C1 mandatory fields on submit (CM-02), C3 blocking on Submit,
// and the Submit command.
// =====================================================================
var thsn = thsn || {};
thsn.complaint = thsn.complaint || {};
 
(function () {
    "use strict";
 
    
    var INCIDENT = { DELAY: 642870000, CANCELLATION: 642870001 };                                  
    var STATUS = { DRAFT: 1, SUBMITTED: 642870001, UNDER_REVIEW: 642870002, INFO_REQUESTED: 642870003 };   
 
    // ---- Fields required on every submit (BRD 5.1). label = text shown to the user. ----
    var ALWAYS_REQUIRED = [
        { name: "thsn_customer",       label: "Customer" },
        { name: "thsn_incidenttype",     label: "Incident Type" },
        { name: "thsn_issuesummary",     label: "Issue Summary" },
        { name: "thsn_description",      label: "Description" },
        { name: "thsn_complaintdate",    label: "Complaint Date" },
        { name: "thsn_channel",          label: "Channel" },
        { name: "thsn_bookingreference", label: "Booking Reference" },
        { name: "thsn_flightnumber",     label: "Flight Number" }
    ];
    // Needed only for one incident type each.
    var DELAY_FIELD  = { name: "thsn_delaydurationhours",      label: "Delay Duration (hours)" };
    var CANCEL_FIELD = { name: "thsn_alternateflightofferedwithin24hours", label: "Alternate Flight Offered Within 24 Hours" };
 
    var SUMMARY_ID = "thsn_c1_summary";   // id of the form-level message
    var FIELD_ID_PREFIX = "thsn_c1_";     // id prefix of the field-level messages
 
    // True when a value is really missing. 0 is a valid Delay Duration, so no "!value" tests.
    function isEmpty(value) {
        return value === null || value === undefined ||
               (typeof value === "string" && value.trim() === "");
    }
 
    // True when the date is after today. Works on a copy, so the field value is not changed.
    function isFutureDate(value) {
        if (isEmpty(value)) { return false; }
        var date = new Date(value.getTime());
        date.setHours(0, 0, 0, 0);
        var today = new Date();
        today.setHours(0, 0, 0, 0);
        return date > today;
    }
 
    // ---------------------------------------------------------------
    // C1 (+ C3 on submit): returns true when the complaint may be submitted.
    // Called only by onSubmit.
    // ---------------------------------------------------------------
    thsn.complaint.validateSubmit = function (formContext) {
        // 1. Remove old messages so the user never sees stale errors.
        ALWAYS_REQUIRED.concat([DELAY_FIELD, CANCEL_FIELD]).forEach(function (f) {
            var control = formContext.getControl(f.name);
            if (control) { control.clearNotification(FIELD_ID_PREFIX + f.name); }
        });
        formContext.ui.clearFormNotification(SUMMARY_ID);
 
        // 2. Build the list of fields needed for this incident type.
        var required = ALWAYS_REQUIRED.slice();
        var type = formContext.getAttribute("thsn_incidenttype").getValue();
        if (type === INCIDENT.DELAY)        { required.push(DELAY_FIELD); }
        if (type === INCIDENT.CANCELLATION) { required.push(CANCEL_FIELD); }
 
        // 3. Find the missing ones and mark each field.
        var missing = [];
        required.forEach(function (f) {
            var attribute = formContext.getAttribute(f.name);
            if (attribute && isEmpty(attribute.getValue())) {
                missing.push(f.label);
                var control = formContext.getControl(f.name);
                if (control) {
                    control.setNotification(f.label + " is required to submit.", FIELD_ID_PREFIX + f.name);
                }
            }
        });
 
        // 4. A future Complaint Date also blocks Submit.
        var futureDate = isFutureDate(formContext.getAttribute("thsn_complaintdate").getValue());
        if (futureDate) {
            // reuse her function so the field shows her message
            validateComplaintDate({ getFormContext: function () { return formContext; } });
        }
 
        // 5. One summary message, then block.
        if (missing.length > 0 || futureDate) {
            var text = [];
            if (missing.length > 0) {
                text.push("Please complete the required fields before submitting: " + missing.join(", ") + ".");
            }
            if (futureDate) { text.push("Complaint Date cannot be in the future."); }
            formContext.ui.setFormNotification(text.join(" "), "ERROR", SUMMARY_ID);
            return false;
        }
        return true;
    };
 
    // ---------------------------------------------------------------
    // Submit command (command bar, parameter: PrimaryControl).
    // Draft -> Submitted, Info Requested -> Under Review (C19).
    // The state machine plugin (C7) still allows or refuses the move.
    // ---------------------------------------------------------------
    thsn.complaint.onSubmit = function (primaryControl) {
        var formContext = primaryControl;
 
        // New record: save first (the create plugin forces Draft), then submit.
        if (!formContext.data.entity.getId()) {
            formContext.data.save().then(function () {
                if (formContext.data.entity.getId()) { thsn.complaint.onSubmit(formContext); }
            });
            return;
        }
 
        if (!thsn.complaint.validateSubmit(formContext)) { return; }  
        var status = formContext.getAttribute("statuscode");
        var current = status.getValue();
        if (current !== STATUS.DRAFT && current !== STATUS.INFO_REQUESTED) {
            formContext.ui.setFormNotification(
                "This complaint can no longer be submitted from its current status.", "ERROR", SUMMARY_ID);
            return;
        }
 
        status.setValue(current === STATUS.INFO_REQUESTED ? STATUS.UNDER_REVIEW : STATUS.SUBMITTED);
        status.setSubmitMode("always");       
        formContext.data.save();               
    };
})();

// =====================================================================
// C8 - lock fields by status
// =====================================================================
(function () {
    "use strict";
 
    var STATUS = {
        DRAFT: 1,
        UNDER_REVIEW: 642870002,
        INFO_REQUESTED: 642870003,
        APPROVED: 642870004,
        REJECTED: 642870005
    };
 
    // Locked in Under Review, Approved and Rejected
    var CORE_FIELDS = ["thsn_incidenttype", "thsn_description", "thsn_bookingreference",
                       "thsn_flightnumber", "thsn_delaydurationhours", "thsn_alternateflight"];
 
    // Locked in Info Requested (the other fields stay editable there)
    var INFO_REQUESTED_LOCKED = ["thsn_complaintdate", "thsn_channel"];
 
    // Locked once the record is saved
    var CUSTOMER_FIELD = "thsn_customer";
 
    // Lock (true) or unlock (false) a list of fields. A field not on the form is skipped.
    function setLocked(formContext, fields, locked) {
        fields.forEach(function (name) {
            var control = formContext.getControl(name);
            if (control) { control.setDisabled(locked); }
        });
    }
 
    function applyLocks(formContext) {
        var formType = formContext.ui.getFormType();      // 1 = new, 2 = existing
        if (formType === 3 || formType === 4) { return; } // read-only or inactive: nothing to do
 
        // A new record has no status yet, so treat it as Draft
        var status = formContext.getAttribute("statuscode").getValue();
        if (status === null) { status = STATUS.DRAFT; }
 
        // Core fields
        var lockCore = (status === STATUS.UNDER_REVIEW ||
                        status === STATUS.APPROVED ||
                        status === STATUS.REJECTED);
        setLocked(formContext, CORE_FIELDS, lockCore);
 
        // Info Requested
        setLocked(formContext, INFO_REQUESTED_LOCKED, status === STATUS.INFO_REQUESTED);
 
        // Customer: locked after the submission
        setLocked(formContext, [CUSTOMER_FIELD], status !== STATUS.DRAFT);
    }
 
    // Form OnLoad (pass execution context as the first parameter)
    thsn.complaint.lockFields = function (executionContext) {
        var formContext = executionContext.getFormContext();
 
        applyLocks(formContext);
 
        // The status changes on the server after Submit, so apply again after each save
        formContext.data.entity.addOnPostSave(function () {
            applyLocks(formContext);
        });
    };
})();
 