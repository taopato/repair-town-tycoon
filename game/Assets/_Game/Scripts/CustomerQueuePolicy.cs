namespace RepairTown
{
    public static class CustomerQueuePolicy
    {
        public static bool CanAccept(int activeCustomers, int maxCustomers, int waiting, int limit, int slotCount)
        {
            return activeCustomers < maxCustomers && waiting < limit && waiting < slotCount;
        }
    }
}
