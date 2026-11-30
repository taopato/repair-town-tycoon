using System;

namespace RepairTown
{
    // Station payments made on the floor and in the management menu share one ledger.
    public static class PurchasePadRules
    {
        public static void Normalize(ShopSave shop)
        {
            if (shop.padPaid == null || shop.padPaid.Length != 3)
            {
                long[] paid = new long[3];
                if (shop.padPaid != null) Array.Copy(shop.padPaid, paid, Math.Min(3, shop.padPaid.Length));
                shop.padPaid = paid;
            }
            for (int i = 0; i < 3; i++) shop.padPaid[i] = Math.Max(0, shop.padPaid[i]);
            shop.rackLevel = Math.Max(0, Math.Min(3, shop.rackLevel));
        }

        public static long RackPrice(long firstStationCost, int level)
        {
            return Math.Max(50, firstStationCost * (Math.Max(0, level) + 1) / 2);
        }

        public static long Remaining(long price, long paid) { return Math.Max(0, price - Math.Max(0, paid)); }

        public static long TickCharge(long price, long paid, long coins, float seconds)
        {
            if (seconds <= 0f || coins <= 0) return 0;
            long step = Math.Max(1, (long)Math.Ceiling(price * Math.Min(seconds, 1f) * 0.25));
            return Math.Min(Math.Min(step, Remaining(price, paid)), coins);
        }
    }
}
