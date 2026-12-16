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
// Required-field errors show on the FIELDS only. The only form-level
// message is the "wrong status" one.
// =====================================================================
var thsn = thsn || {};
thsn.complaint = thsn.complaint || {};

// Column used by Submit (C1) and by the status locks (C8).
// TODO: confirm this is the real logical name of the Yes/No column on the Complaint table.
thsn.complaint.ALTERNATE_FLIGHT_FIELD = "thsn_alternateflightofferedwithin24hours";

(function () {
    "use strict";

    var INCIDENT = { DELAY: 642870000, CANCELLATION: 642870001 };
    var STATUS = { DRAFT: 1, SUBMITTED: 642870001, UNDER_REVIEW: 642870002, INFO_REQUESTED: 642870003 };

    // ---- Fields required on every submit (BRD 5.1). label = text shown to the user. ----
    var ALWAYS_REQUIRED = [
        { name: "thsn_customer", label: "Customer" },
        { name: "thsn_incidenttype", label: "Incident Type" },
        { name: "thsn_issuesummary", label: "Issue Summary" },
        { name: "thsn_description", label: "Description" },
        { name: "thsn_complaintdate", label: "Complaint Date" },
        { name: "thsn_channel", label: "Channel" },
        { name: "thsn_bookingreference", label: "Booking Reference" },
        { name: "thsn_flightnumber", label: "Flight Number" }
    ];
    // Needed only for one incident type each.
    var DELAY_FIELD = { name: "thsn_delaydurationhours", label: "Delay Duration (hours)" };
    var CANCEL_FIELD = { name: thsn.complaint.ALTERNATE_FLIGHT_FIELD, label: "Alternate Flight Offered Within 24 Hours" };

    var STATUS_MESSAGE_ID = "thsn_submit_status"; // the only form-level message
    var FIELD_ID_PREFIX = "thsn_c1_";             // id prefix of the field-level messages

    // True when a value is really missing. 0 and "No" (false) are valid, so no "!value" tests.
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

    // Removes the "required" messages of C1 (field level) and the wrong-status message.
    function clearRequiredMessages(formContext) {
        ALWAYS_REQUIRED.concat([DELAY_FIELD, CANCEL_FIELD]).forEach(function (f) {
            var control = formContext.getControl(f.name);
            if (control) { control.clearNotification(FIELD_ID_PREFIX + f.name); }
        });
        formContext.ui.clearFormNotification(STATUS_MESSAGE_ID);
    }

    // ---------------------------------------------------------------
    // C1 (+ C3 on submit): returns true when the complaint may be submitted.
    // Shows messages on the fields only.
    // ---------------------------------------------------------------

    // Removes the "required" error of a field as soon as the user changes it
    function clearFieldError(executionContext) {
        var attribute = executionContext.getEventSource();
        var control = executionContext.getFormContext().getControl(attribute.getName());
        if (control) { control.clearNotification(FIELD_ID_PREFIX + attribute.getName()); }
    }
    
    thsn.complaint.validateSubmit = function (formContext) {
        // 1. Remove old field messages so the user never sees stale errors.
        clearRequiredMessages(formContext);

        // 2. Build the list of fields needed for this incident type.
        var required = ALWAYS_REQUIRED.slice();
        var type = formContext.getAttribute("thsn_incidenttype").getValue();
        if (type === INCIDENT.DELAY) { required.push(DELAY_FIELD); }
        if (type === INCIDENT.CANCELLATION) { required.push(CANCEL_FIELD); }

        // 3. Find the missing ones and mark each field.
        var firstMissing = null;
        required.forEach(function (f) {
            var attribute = formContext.getAttribute(f.name);
            if (attribute && isEmpty(attribute.getValue())) {
                var control = formContext.getControl(f.name);
                 if (control) {
                control.setNotification(f.label + " is required to submit.", FIELD_ID_PREFIX + f.name);
                attribute.removeOnChange(clearFieldError);   // new
                attribute.addOnChange(clearFieldError);      // new
                if (firstMissing === null) { firstMissing = control; }
            }
            }
        });

        // 4. A future Complaint Date also blocks Submit (message shows on the field).
        var futureDate = isFutureDate(formContext.getAttribute("thsn_complaintdate").getValue());
        if (futureDate) {
            validateComplaintDate({ getFormContext: function () { return formContext; } });
        }

        // 4b. Format checks on Booking Reference, Flight Number, Summary and Description
        var textOk = thsn.complaint.checkAllText(formContext);

        // 5. Block the submit. Move the user to the first problem field
        //    (this also switches to its tab if it is on another tab).
        if (firstMissing !== null || futureDate || !textOk) {
            if (firstMissing !== null) { firstMissing.setFocus(); }
            return false;
        }
        return true;
    };

    // ---------------------------------------------------------------
    // Form OnSave (pass execution context as first parameter, first in the list).
    // Removes the red "required" errors left by a failed Submit, so a plain
    // Save of the Draft can go through. Format errors (booking, flight, ...)
    // are not removed here: wrong data must still be fixed before saving.
    // ---------------------------------------------------------------
    thsn.complaint.clearSubmitErrors = function (executionContext) {
        var formContext = executionContext.getFormContext();
        clearRequiredMessages(formContext);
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
            // The only form-level message
            formContext.ui.setFormNotification(
                "This complaint can no longer be submitted from its current status.",
                "ERROR", STATUS_MESSAGE_ID);
            return;
        }

        // Send the scenario fields with the status, so the plugins see them
        // even when only the status is changed.
        [DELAY_FIELD.name, CANCEL_FIELD.name, "thsn_incidenttype"].forEach(function (name) {
            var attribute = formContext.getAttribute(name);
            if (attribute) { attribute.setSubmitMode("always"); }
        });

        status.setValue(current === STATUS.INFO_REQUESTED ? STATUS.UNDER_REVIEW : STATUS.SUBMITTED);
        status.setSubmitMode("always");

        formContext.data.save().then(
            function () {
                // Saved: nothing more to do
            },
            function () {
                // The save was refused (for example by a plugin), so put the old status back
                status.setValue(current);
                status.setSubmitMode("dirty");
            }
        );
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
        "thsn_flightnumber", "thsn_delaydurationhours", thsn.complaint.ALTERNATE_FLIGHT_FIELD];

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
        var formType = formContext.ui.getFormType(); // 1 = new, 2 = existing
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

// =====================================================================
// BASIC FIELD VALIDATION
// Booking Reference, Flight Number, Issue Summary, Description
// Each check returns true when the value is fine (or empty).
// =====================================================================
(function () {
    "use strict";

    // ---- Rules ----
    var BOOKING_PATTERN = /^[A-Z0-9]{5,8}$/;            // 5 to 8 letters or numbers
    var FLIGHT_PATTERN = /^[A-Z0-9]{2}[0-9]{1,4}[A-Z]?$/; // airline code + 1 to 4 digits
    var SUMMARY_MIN = 5;
    var DESCRIPTION_MIN = 20;

    // ---- Show or clear a message on a field ----
    function setError(formContext, field, id, message) {
        var control = formContext.getControl(field);
        control.clearNotification(id);
        if (message) {
            control.setNotification(message, id);
            return false;
        }
        return true;
    }

    // ---- Booking Reference ----
    function checkBooking(formContext) {
        var attribute = formContext.getAttribute("thsn_bookingreference");
        var value = attribute.getValue();
        if (!value) { return setError(formContext, "thsn_bookingreference", "booking", null); }

        // Fix what is safe: remove spaces and dashes, use capital letters
        var clean = value.replace(/[\s-]/g, "").toUpperCase();
        attribute.setValue(clean);

        var message = null;
        if (!BOOKING_PATTERN.test(clean)) {
            message = "Booking Reference must be 5 to 8 letters or numbers, with no symbols. Example: AB123";
        }
        return setError(formContext, "thsn_bookingreference", "booking", message);
    }

    // ---- Flight Number ----
    function checkFlight(formContext) {
        var attribute = formContext.getAttribute("thsn_flightnumber");
        var value = attribute.getValue();
        if (!value) { return setError(formContext, "thsn_flightnumber", "flight", null); }

        var clean = value.replace(/[\s-]/g, "").toUpperCase();
        attribute.setValue(clean);

        var message = null;
        if (!FLIGHT_PATTERN.test(clean)) {
            message = "Flight Number must be the airline code followed by digits, with no symbols. Example: AI202";
        }
        return setError(formContext, "thsn_flightnumber", "flight", message);
    }

    // ---- Issue Summary ----
    function checkSummary(formContext) {
        var attribute = formContext.getAttribute("thsn_issuesummary");
        var value = attribute.getValue();
        if (!value) { return setError(formContext, "thsn_issuesummary", "summary", null); }

        var clean = value.trim();
        attribute.setValue(clean);

        var message = null;
        if (clean.length < SUMMARY_MIN || !/[A-Za-z]/.test(clean)) {
            message = "Please describe the problem in a few words. Example: Flight delayed by 5 hours";
        }
        return setError(formContext, "thsn_issuesummary", "summary", message);
    }

    // ---- Description ----
    function checkDescription(formContext) {
        var attribute = formContext.getAttribute("thsn_description");
        var value = attribute.getValue();
        if (!value) { return setError(formContext, "thsn_description", "description", null); }

        var clean = value.trim();
        attribute.setValue(clean);

        var message = null;
        if (clean.length < DESCRIPTION_MIN || !/[A-Za-z]/.test(clean)) {
            message = "Please add more detail about what happened (at least 20 characters).";
        }
        return setError(formContext, "thsn_description", "description", message);
    }

    // ---- Form events (OnChange, pass execution context as first parameter) ----
    thsn.complaint.validateBookingReference = function (ctx) { checkBooking(ctx.getFormContext()); };
    thsn.complaint.validateFlightNumber = function (ctx) { checkFlight(ctx.getFormContext()); };
    thsn.complaint.validateIssueSummary = function (ctx) { checkSummary(ctx.getFormContext()); };
    thsn.complaint.validateDescription = function (ctx) { checkDescription(ctx.getFormContext()); };

    // ---- Used by Submit: true when all four are fine ----
    thsn.complaint.checkAllText = function (formContext) {
        var booking = checkBooking(formContext);
        var flight = checkFlight(formContext);
        var summary = checkSummary(formContext);
        var description = checkDescription(formContext);
        return booking && flight && summary && description;
    };
})();
