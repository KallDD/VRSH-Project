using UnityEngine;

public class InteractionScript : Interactive
{

    public NuclearExplosionController explosionController;

    public new void Interact()
    {   
        explosionController.Play();
    }
}
