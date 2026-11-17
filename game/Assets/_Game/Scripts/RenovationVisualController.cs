using UnityEngine;

namespace RepairTown
{
    public sealed class RenovationVisualController : MonoBehaviour
    {
        private readonly GameObject[,] stages = new GameObject[BuildingInvestment.PartCount, 4];
        private GameObject starterInterior;
        private GameObject upgradedInterior;

        public void RegisterWorkshopInteriors(GameObject starter, GameObject upgraded)
        {
            starterInterior = starter;
            upgradedInterior = upgraded;
        }

        public void Register(RenovationPart part, int stage, GameObject visual)
        {
            stages[(int)part, stage - 1] = visual;
        }

        public void Refresh(BuildingRenovationSave state)
        {
            if (starterInterior != null) starterInterior.SetActive(state.level < 2);
            if (upgradedInterior != null) upgradedInterior.SetActive(state.level >= 2);
            for (int part = 0; part < BuildingInvestment.PartCount; part++)
            {
                int visibleStage = BuildingInvestment.VisualStage(state, (RenovationPart)part);
                for (int stage = 0; stage < 4; stage++)
                    if (stages[part, stage] != null) stages[part, stage].SetActive(stage < visibleStage);
            }
        }
    }
}
