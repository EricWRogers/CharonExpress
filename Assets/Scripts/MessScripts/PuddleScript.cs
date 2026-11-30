using UnityEngine;

public class PuddleScript : MonoBehaviour
{
    private int health = 5;

    private void Start()
    {
        health = 5;
    }

    private void OnTriggerStay(Collider collider)
    {
        if (collider.gameObject.name == "Player")
        {
            player player = collider.gameObject.GetComponent<player>();
            player.slowedCoefficient = 0.3f;
            player.inPuddle = true;
            
        }
    }

    private void OnTriggerExit(Collider collider)
    {
        if (collider.gameObject.name == "Player")
        {
            player player = collider.gameObject.GetComponent<player>();
            player.slowedCoefficient = 1.0f;
            player.inPuddle = false;
        }
    }

    public bool Shrink()
    {
        transform.localScale = transform.localScale - new Vector3(0.2f, 0.2f, 0.2f);
        health -= 1;
        if (health <= 0)
        {
            PuddleManagerScript.Instance.PuddleCleaned();
            Destroy(gameObject);
            return true;
        }
        else
        {
            return false;
        }
    }

}
