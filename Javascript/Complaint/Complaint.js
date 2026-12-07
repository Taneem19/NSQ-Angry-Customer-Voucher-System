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
