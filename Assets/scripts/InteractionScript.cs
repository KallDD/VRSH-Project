using UnityEngine;

public class InteractionScript : Interactive
{
    public NukeExplosion explosion;
    public NuclearExplosion explosion2d;

    public new void Interact()
    {   
        explosion2d.Play(new Vector3(0, 0, 500f)); 
        //explosion.Detonate();
    }
}
