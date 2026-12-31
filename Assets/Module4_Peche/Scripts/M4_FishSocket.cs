using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace OceanExplorer.Module4
{
    // Ancrage (XR Socket) de la règle : il n'accepte que les poissons pêchés, jamais les appâts.
    public class M4_FishSocket : XRSocketInteractor
    {
        static bool IsFish(IXRInteractable i)
        {
            if (i == null || i.transform == null) return false;
            M4_LandedFish fish = i.transform.GetComponent<M4_LandedFish>();
            return fish != null && !fish.IgnoreBoard;   // pas s'il vole vers le vivier ou l'eau
        }

        public override bool CanHover(IXRHoverInteractable interactable)
        {
            return IsFish(interactable) && base.CanHover(interactable);
        }

        public override bool CanSelect(IXRSelectInteractable interactable)
        {
            return IsFish(interactable) && base.CanSelect(interactable);
        }
    }
}
