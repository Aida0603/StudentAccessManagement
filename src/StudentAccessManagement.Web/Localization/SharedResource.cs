namespace StudentAccessManagement.Web.Localization;

/// <summary>
/// Marker type for the shared UI strings in
/// Resources/Localization/SharedResource.{kk-KZ|ru-RU|en-US}.resx.
/// There is deliberately no culture-neutral .resx: a missing translation shows
/// up as its raw key (for example "Nav.Students") and is caught by the tests.
/// </summary>
public sealed class SharedResource;
