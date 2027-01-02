namespace MemberService.Auth;

public enum Policy
{
    IsAdmin,

    CanToggleRoles,
    CanToggleUserFeeExemption,
    CanChangeUserEmail,

    CanCreateEvent,

    CanListEvents,
    CanViewEvent,
    CanEditEvent,
    CanSetEventSignupStatus,
    CanSendEventEmail,
    CanEditEventSignup,
    CanEditEventOrganizers,

    CanSetPresence,
    CanAddPresenceLesson,

    CanCreateSurvey,
    CanViewSurvey,
    CanEditSurvey,

    CanViewMembers,
    CanViewOlderMembers,
    CanSendEmailToMembers,
    CanAddManualPayment,
    CanUpdatePayments,
    CanSeeStripeLink,

    CanViewSemester,
    CanCreateSemester,
    CanCreateSemesterEvent,
    CanEditSemester,
    CanEditSemesterRoles,
    CanPreviewSemesterSignup,

    CanCreateAnnualMeeting,
    CanEditAnnualMeeting,
    CanViewAnnualMeetingAttendees,

    CanListPayments,

    CanManageInventory,
    CanBorrowInventory,

    CanViewReports,

    CanEditMemberConsent,

    CanPlanCourses,

    CanEditPrices,
    CanEditSocialAmbassador,
}
