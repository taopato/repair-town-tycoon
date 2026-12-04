using System;

namespace RepairTown
{
    public static class UstaRules
    {
        public const int Workshops = 4;
        public const int MaxBenches = 4;           // slots per workshop in the save (the game uses up to 3)
        public const float WalkSpeed = 4.6f;
        public const float HelpFactor = 2f;
        public const float ApprenticeFactor = 1.25f;

        public static void Normalize(GameSave save)
        {
            if (save == null) return;
            if (save.apprentices == null || save.apprentices.Length != Workshops)
            {
                bool[] hired = new bool[Workshops];
                if (save.apprentices != null) Array.Copy(save.apprentices, hired, Math.Min(save.apprentices.Length, Workshops));
                save.apprentices = hired;
            }
        }

        public static float RepairFactor(bool playerHelping, bool apprenticeHelping)
        {
            return (playerHelping ? HelpFactor : 1f) * (apprenticeHelping ? ApprenticeFactor : 1f);
        }

        public static long ApprenticePrice(int shop, int cityIndex)
        {
            return Math.Max(100, RegisterRules.ManagerPrice(shop, cityIndex) * 3 / 5);
        }

    }
}
