using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace StudentAccessManagement.Web.Services;

/// <summary>
/// Stores one already-localized toast message in TempData; the layout shows it
/// after the next redirect (Post/Redirect/Get pattern).
/// </summary>
public static class ToastExtensions
{
    public const string SuccessKey = "Toast.Success";
    public const string ErrorKey = "Toast.Error";
    public const string InfoKey = "Toast.Info";

    public static void ToastSuccess(this ITempDataDictionary tempData, string message) => tempData[SuccessKey] = message;

    public static void ToastError(this ITempDataDictionary tempData, string message) => tempData[ErrorKey] = message;

    public static void ToastInfo(this ITempDataDictionary tempData, string message) => tempData[InfoKey] = message;
}
