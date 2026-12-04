using TWGSRussifier.API;

namespace TWGSRussifier.Tables
{
    /// <summary>
    /// The lab teleporter room: the four "Select Destination" labels (3D TextMeshPro text; the game's TextLocalizer works
    /// on any TMP_Text). Root: the room function's <c>teleporterObjects</c> (TeleporterRoomFunctionObjectBase), which the
    /// game moves under the room's objects in TeleporterRoomFunction.Initialize. TeleporterRoomFunction.Setup switches on
    /// the one label of the room's own number; each key lists the other three numbers in the label's spacing.
    /// Applied by <see cref="TWGSRussifier.Patches.BindingHooks"/> in every level that has the room (1.5.5 did it only
    /// when the level's name contained Laboratory_Lvl4 or Laboratory_Lvl5).
    /// </summary>
    internal static class TeleporterTables
    {
        public static readonly BindingTable Labels = new BindingTable("teleporter-labels",
            new BindingEntry("RoomLabels_0/Text (TMP)") { Key = "TWGS_RoomLabel_0" },
            new BindingEntry("RoomLabels_1/Text (TMP)") { Key = "TWGS_RoomLabel_1" },
            new BindingEntry("RoomLabels_2/Text (TMP)") { Key = "TWGS_RoomLabel_2" },
            new BindingEntry("RoomLabels_3/Text (TMP)") { Key = "TWGS_RoomLabel_3" });
    }
}
