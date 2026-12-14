namespace NewAgeQoL
{
    internal static class HaulPanel
    {
        internal const string ButtonName = "QoLHaulButton";

        internal static string Hint()
        {
            return Lang.T("Добыча: что набил за час, день и неделю");
        }

        internal static void Click()
        {
            HaulWindow.Toggle();
        }
    }
}
