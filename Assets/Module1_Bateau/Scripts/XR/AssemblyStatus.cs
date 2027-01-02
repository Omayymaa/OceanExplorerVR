using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Voyant "Materiel pret" (Chapitre 6, 3.3 : valider l'assemblage).
// Le voyant s'allume quand les 3 sockets du rangement du pilote sont occupes,
// et s'eteint des qu'une piece est retiree.
public class AssemblyStatus : MonoBehaviour
{
    [SerializeField] private XRSocketInteractor[] sockets;
    [SerializeField] private GameObject successIndicator;

    private void Update()
    {
        bool complete = sockets != null && sockets.Length == 3;
        if (complete)
        {
            foreach (var socket in sockets)
            {
                if (socket == null || !socket.hasSelection)
                {
                    complete = false;
                    break;
                }
            }
        }

        if (successIndicator != null && successIndicator.activeSelf != complete)
            successIndicator.SetActive(complete);
    }
}
