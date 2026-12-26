using System.Text;
using System.Diagnostics;
using System.Globalization;
using WindowsMetrics.Models.Localization;

namespace WindowsMetrics.Models.Hotkeys;

/// <summary>
/// Catalog entry for one internal command.
/// </summary>
/// <param name="Id">Command ID (0-120 = base commands, 200-229 = app extensions, 230-239 = window operations and virtual desktops).</param>
/// <param name="Category">Category (used to assign the implementation to Commands/*.cs.
/// Not used for UI display. The category and the display name prefix do not necessarily match. Example: ID 6 has Category="System"
/// (implemented by SystemCommands) and Label="System: Task Manager (Ctrl+Shift+Esc)").</param>
/// <param name="Label">Label shown in the list on the settings screen. Describes the actual behavior.
/// A display string that is complete by itself (
/// <c>LabelFor</c> returns it as is and does not concatenate Category).</param>
public readonly record struct CommandCatalogEntry(int Id, string Category, string Label);

/// <summary>
/// Internal command catalog (table of ID → category → display name for the 118 commands that have an execution path).
///
/// Breakdown: power 8, volume 7, media 8, window 24, screen edge 8, mouse 9, process 8,
/// text and macros 5, display 2, system 21, virtual desktop 8, app extensions 10 = 118 in total.
///
/// The command list on the settings screen is generated from this catalog (<see cref="All"/>).
/// Display names match the actual behavior, and the default Windows shortcut for the same operation is added when there is one.
/// </summary>
public static class CommandCatalog
{
    private static readonly CompositeFormat CommandUnimplementedFormat = CompositeFormat.Parse(UiStrings.Command_Unimplemented);

    /// <summary>
    /// The 118 commands that have an execution path. The order follows the categories and listing order of the catalog document.
    /// </summary>
    public static readonly IReadOnlyList<CommandCatalogEntry> All =
    [
        // === Power (8) ===
        new(2, UiStrings.Category_Power, UiStrings.Command_002),
        new(3, UiStrings.Category_Power, UiStrings.Command_003),
        new(4, UiStrings.Category_Power, UiStrings.Command_004),
        new(5, UiStrings.Category_Power, UiStrings.Command_005),
        new(19, UiStrings.Category_Power, UiStrings.Command_019),
        new(38, UiStrings.Category_Power, UiStrings.Command_038),
        new(63, UiStrings.Category_Power, UiStrings.Command_063),
        new(64, UiStrings.Category_Power, UiStrings.Command_064),

        // === Volume (7) ===
        new(13, UiStrings.Category_Volume, UiStrings.Command_013),
        new(14, UiStrings.Category_Volume, UiStrings.Command_014),
        new(15, UiStrings.Category_Volume, UiStrings.Command_015),
        new(16, UiStrings.Category_Volume, UiStrings.Command_016),
        new(17, UiStrings.Category_Volume, UiStrings.Command_017),
        new(58, UiStrings.Category_Volume, UiStrings.Command_058),
        new(78, UiStrings.Category_Volume, UiStrings.Command_078),

        // === Media (8) ===
        new(0, UiStrings.Category_Media, UiStrings.Command_000),
        new(1, UiStrings.Category_Media, UiStrings.Command_001),
        new(39, UiStrings.Category_Media, UiStrings.Command_039),
        new(40, UiStrings.Category_Media, UiStrings.Command_040),
        new(41, UiStrings.Category_Media, UiStrings.Command_041),
        new(42, UiStrings.Category_Media, UiStrings.Command_042),
        new(100, UiStrings.Category_Media, UiStrings.Command_100),
        new(120, UiStrings.Category_Media, UiStrings.Command_120),

        // === Window (24) ===
        new(7, UiStrings.Category_Window, UiStrings.Command_007),
        new(8, UiStrings.Category_Window, UiStrings.Command_008),
        new(9, UiStrings.Category_Window, UiStrings.Command_009),
        new(10, UiStrings.Category_Window, UiStrings.Command_010),
        new(25, UiStrings.Category_Window, UiStrings.Command_025),
        new(28, UiStrings.Category_Window, UiStrings.Command_028),
        new(65, UiStrings.Category_Window, UiStrings.Command_065),
        new(77, UiStrings.Category_Window, UiStrings.Command_077),
        new(81, UiStrings.Category_Window, UiStrings.Command_081),
        new(83, UiStrings.Category_Window, UiStrings.Command_083),
        new(84, UiStrings.Category_Window, UiStrings.Command_084),
        new(90, UiStrings.Category_Window, UiStrings.Command_090),
        new(101, UiStrings.Category_Window, UiStrings.Command_101),
        new(102, UiStrings.Category_Window, UiStrings.Command_102),
        new(110, UiStrings.Category_Window, UiStrings.Command_110),
        new(111, UiStrings.Category_Window, UiStrings.Command_111),
        new(112, UiStrings.Category_Window, UiStrings.Command_112),
        new(115, UiStrings.Category_Window, UiStrings.Command_115),

        new(230, UiStrings.Category_Window, UiStrings.Command_230),
        new(231, UiStrings.Category_Window, UiStrings.Command_231),
        new(232, UiStrings.Category_Window, UiStrings.Command_232),
        new(233, UiStrings.Category_Window, UiStrings.Command_233),
        new(234, UiStrings.Category_Window, UiStrings.Command_234),
        new(235, UiStrings.Category_Window, UiStrings.Command_235),

        // === Screen edge (8) ===
        new(29, UiStrings.Category_ScreenEdge, UiStrings.Command_029),
        new(30, UiStrings.Category_ScreenEdge, UiStrings.Command_030),
        new(31, UiStrings.Category_ScreenEdge, UiStrings.Command_031),
        new(32, UiStrings.Category_ScreenEdge, UiStrings.Command_032),
        new(33, UiStrings.Category_ScreenEdge, UiStrings.Command_033),
        new(34, UiStrings.Category_ScreenEdge, UiStrings.Command_034),
        new(35, UiStrings.Category_ScreenEdge, UiStrings.Command_035),
        new(36, UiStrings.Category_ScreenEdge, UiStrings.Command_036),

        // === Mouse (9) ===
        new(37, UiStrings.Category_Mouse, UiStrings.Command_037),
        new(43, UiStrings.Category_Mouse, UiStrings.Command_043),
        new(44, UiStrings.Category_Mouse, UiStrings.Command_044),
        new(45, UiStrings.Category_Mouse, UiStrings.Command_045),
        new(75, UiStrings.Category_Mouse, UiStrings.Command_075),
        new(76, UiStrings.Category_Mouse, UiStrings.Command_076),
        new(79, UiStrings.Category_Mouse, UiStrings.Command_079),
        new(80, UiStrings.Category_Mouse, UiStrings.Command_080),
        new(108, UiStrings.Category_Mouse, UiStrings.Command_108),

        // === Process (8) ===
        new(11, UiStrings.Category_Process, UiStrings.Command_011),
        new(20, UiStrings.Category_Process, UiStrings.Command_020),
        new(46, UiStrings.Category_Process, UiStrings.Command_046),
        new(47, UiStrings.Category_Process, UiStrings.Command_047),
        new(48, UiStrings.Category_Process, UiStrings.Command_048),
        new(49, UiStrings.Category_Process, UiStrings.Command_049),
        new(59, UiStrings.Category_Process, UiStrings.Command_059),
        new(60, UiStrings.Category_Process, UiStrings.Command_060),

        // === Text and macros (5) ===
        new(26, UiStrings.Category_TextMacro, UiStrings.Command_026),
        new(27, UiStrings.Category_TextMacro, UiStrings.Command_027),
        new(67, UiStrings.Category_TextMacro, UiStrings.Command_067),
        new(74, UiStrings.Category_TextMacro, UiStrings.Command_074),
        new(94, UiStrings.Category_TextMacro, UiStrings.Command_094),

        // === Display (2) ===
        new(18, UiStrings.Category_Display, UiStrings.Command_018),
        new(23, UiStrings.Category_Display, UiStrings.Command_023),

        // === System (21) ===
        new(6, UiStrings.Category_System, UiStrings.Command_006),
        new(12, UiStrings.Category_System, UiStrings.Command_012),
        new(22, UiStrings.Category_System, UiStrings.Command_022),
        new(24, UiStrings.Category_System, UiStrings.Command_024),
        new(61, UiStrings.Category_System, UiStrings.Command_061),
        new(66, UiStrings.Category_System, UiStrings.Command_066),
        new(70, UiStrings.Category_System, UiStrings.Command_070),
        new(85, UiStrings.Category_System, UiStrings.Command_085),
        new(86, UiStrings.Category_System, UiStrings.Command_086),
        new(87, UiStrings.Category_System, UiStrings.Command_087),
        new(88, UiStrings.Category_System, UiStrings.Command_088),
        new(95, UiStrings.Category_System, UiStrings.Command_095),
        new(96, UiStrings.Category_System, UiStrings.Command_096),
        new(97, UiStrings.Category_System, UiStrings.Command_097),
        new(98, UiStrings.Category_System, UiStrings.Command_098),
        new(99, UiStrings.Category_System, UiStrings.Command_099),
        new(104, UiStrings.Category_System, UiStrings.Command_104),
        new(105, UiStrings.Category_System, UiStrings.Command_105),
        new(109, UiStrings.Category_System, UiStrings.Command_109),
        new(113, UiStrings.Category_System, UiStrings.Command_113),
        new(114, UiStrings.Category_System, UiStrings.Command_114),

        // === Virtual desktop (8) ===
        new(116, UiStrings.Category_VirtualDesktop, UiStrings.Command_116),
        new(117, UiStrings.Category_VirtualDesktop, UiStrings.Command_117),
        new(118, UiStrings.Category_VirtualDesktop, UiStrings.Command_118),
        new(119, UiStrings.Category_VirtualDesktop, UiStrings.Command_119),
        new(236, UiStrings.Category_VirtualDesktop, UiStrings.Command_236),
        new(237, UiStrings.Category_VirtualDesktop, UiStrings.Command_237),
        new(238, UiStrings.Category_VirtualDesktop, UiStrings.Command_238),
        new(239, UiStrings.Category_VirtualDesktop, UiStrings.Command_239),

        // === App extensions (10) ===
        new(200, UiStrings.Category_App, UiStrings.Command_200),
        new(201, UiStrings.Category_App, UiStrings.Command_201),
        new(202, UiStrings.Category_App, UiStrings.Command_202),
        new(203, UiStrings.Category_App, UiStrings.Command_203),
        new(210, UiStrings.Category_App, UiStrings.Command_210),
        new(211, UiStrings.Category_App, UiStrings.Command_211),
        new(212, UiStrings.Category_App, UiStrings.Command_212),
        new(220, UiStrings.Category_App, UiStrings.Command_220),
        new(221, UiStrings.Category_App, UiStrings.Command_221),
        new(222, UiStrings.Category_App, UiStrings.Command_222),
    ];

    /// <summary>
    /// Reverse lookup index by ID for <see cref="All"/>. Kept to make <see cref="IsImplemented"/> /
    /// <c>LabelFor</c> O(1) (so that the 118 entries are not searched linearly every time).
    /// <c>CommandCatalogEntry</c> is a readonly record struct, so the Id of its default value is 0
    /// (ID 0 = "Open the CD tray" is a real, valid ID), but Dictionary.TryGetValue does not confuse
    /// "not found" with "default value", so this collision is not a problem.
    /// </summary>
    private static readonly Dictionary<int, CommandCatalogEntry> ById =
        All.ToDictionary(e => e.Id, e => e);

    /// <summary>
    /// The 23 IDs that have no execution path (7 not registered in dispatch + 16 not handled by the dispatch target).
    /// If the existing settings have entries with these IDs, the settings are kept, and in the list
    /// <c>LabelFor</c> returns "(Not implemented: ID)". At execution time CommandExecutor returns
    /// InvalidCommand and only logs a warning; the app does not crash.
    /// </summary>
    private static readonly HashSet<int> ExcludedIds =
    [
        21, 50, 51, 52, 53, 54, 55, 56, 57, 62, 68, 69, 71, 72, 73, 82, 89, 91, 92, 93, 103, 106, 107,
    ];

    /// <summary>
    /// Self-consistency check at type initialization (Debug builds only. <c>Debug.Assert</c>
    /// calls are removed in Release, so there is no runtime cost).
    /// Guarantees exactly 118 entries, no duplicate IDs, and no overlap with the 23 excluded IDs.
    /// CommandCatalogTests performs equivalent checks, but this lets implementation mistakes be detected early,
    /// at type initialization (debugging principle: a permanent fix is loosely coupled and does not affect other features).
    /// </summary>
    static CommandCatalog()
    {
        Debug.Assert(All.Count == 118, "CommandCatalog.All must have 118 entries.");
        Debug.Assert(All.Select(e => e.Id).Distinct().Count() == All.Count, "CommandCatalog.All has duplicate IDs.");
        Debug.Assert(!All.Any(e => ExcludedIds.Contains(e.Id)), "CommandCatalog.All contains an ID that has no execution path.");
    }

    /// <summary>Whether the specified ID is one of the 118 that have an execution path.</summary>
    public static bool IsImplemented(int id) => ById.ContainsKey(id);

    /// <summary>
    /// Returns the label shown in the list on the settings screen. For an ID that is not in the catalog
    /// (one of the 23 without an execution path, or an unknown ID), returns "(Not implemented: ID)".
    /// <see cref="CommandCatalogEntry.Label"/> is a display string that is complete by itself
    /// (e.g. "Power: Shut down", "Open the CD tray"), so
    /// <see cref="CommandCatalogEntry.Category"/> is not concatenated here (concatenating it would
    /// produce a double prefix such as "Power: Power: Shut down").
    /// </summary>
    public static string LabelFor(int id) =>
        ById.TryGetValue(id, out CommandCatalogEntry entry)
            ? entry.Label
            : string.Format(CultureInfo.CurrentCulture, CommandUnimplementedFormat, id);
}
