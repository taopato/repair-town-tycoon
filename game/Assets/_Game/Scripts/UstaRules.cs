using System;

namespace RepairTown
{
    // v26 "Usta modu": the player's own technician walks the shop. Every repair uses a spare part from its bench;
    // a bench without parts works slowly. Standing next to a bench speeds its repair up. Apprentices carry parts on their own.
    public static class UstaRules
    {
        public const int Workshops = 4;
        public const int MaxBenches = 4;           // slots per workshop in the save (the game uses up to 3)
        public const int MaxParts = 4;             // boxes a bench holds
        public const float NoPartsFactor = 0.45f;  // a bench with no parts repairs at this speed
        public const float HelpFactor = 2.0f;      // the player standing at a bench
        public const float WalkSpeed = 4.6f;
        public const float ApprenticeSpeed = 3.0f;

        public static void Normalize(GameSave save)
        {
            if (save == null) return;
            if (save.benchParts == null || save.benchParts.Length != Workshops * MaxBenches)
            {
                int[] parts = new int[Workshops * MaxBenches];
                for (int i = 0; i < parts.Length; i++)
                    parts[i] = save.benchParts != null && i < save.benchParts.Length ? save.benchParts[i] : MaxParts;
                save.benchParts = parts;
            }
            for (int i = 0; i < save.benchParts.Length; i++) save.benchParts[i] = Math.Max(0, Math.Min(MaxParts, save.benchParts[i]));
            if (save.apprentices == null || save.apprentices.Length != Workshops)
            {
                bool[] hired = new bool[Workshops];
                if (save.apprentices != null) Array.Copy(save.apprentices, hired, Math.Min(save.apprentices.Length, Workshops));
                save.apprentices = hired;
            }
        }

        public static int Slot(int shop, int bench) { return Math.Max(0, Math.Min(Workshops - 1, shop)) * MaxBenches + Math.Max(0, Math.Min(MaxBenches - 1, bench)); }

        // How fast a bench repairs: parts on the bench and whether the player helps.
        public static float RepairFactor(int parts, bool playerHelping)
        {
            return (parts > 0 ? 1f : NoPartsFactor) * (playerHelping ? HelpFactor : 1f);
        }

        // Boxes the player can carry: grows with every workshop that is open.
        public static int CarryCapacity(int openWorkshops) { return 3 + 2 * Math.Max(0, Math.Min(Workshops, openWorkshops) - 1); }

        public static int ApprenticeCapacity { get { return 3; } }

        public static long ApprenticePrice(int shop, int cityIndex)
        {
            return Math.Max(100, RegisterRules.ManagerPrice(shop, cityIndex) * 3 / 5);
        }

        // Uses one part after a finished repair; false when the bench had none.
        public static bool UsePart(GameSave save, int shop, int bench)
        {
            int slot = Slot(shop, bench);
            if (save.benchParts[slot] <= 0) return false;
            save.benchParts[slot]--;
            return true;
        }

        // Puts one box on the bench; false when it is already full.
        public static bool AddPart(GameSave save, int shop, int bench)
        {
            int slot = Slot(shop, bench);
            if (save.benchParts[slot] >= MaxParts) return false;
            save.benchParts[slot]++;
            return true;
        }
    }
}
