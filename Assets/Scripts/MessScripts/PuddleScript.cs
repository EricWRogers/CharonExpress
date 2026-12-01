using UnityEngine;
using DG.Tweening;

public class PuddleScript : MonoBehaviour
{
    private int health = 5;

    private void Start()
    {
        health = 5;
        transform.localScale = new Vector3(0f, 0f, 0f);
        SpawnTween(transform);
        transform.GetChild(0).gameObject.SetActive(false);
    }

    private void OnTriggerStay(Collider collider)
    {
        if (collider.gameObject.name == "Player")
        {
            player player = collider.gameObject.GetComponent<player>();
            player.slowedCoefficient = 0.3f;
            player.inPuddle = true;
            transform.GetChild(0).gameObject.SetActive(true);
        }
    }

    private void OnTriggerExit(Collider collider)
    {
        if (collider.gameObject.name == "Player")
        {
            player player = collider.gameObject.GetComponent<player>();
            player.slowedCoefficient = 1.0f;
            player.inPuddle = false;
            transform.GetChild(0).gameObject.SetActive(false);
        }
    }

    public bool Shrink()
    {
        CleanStepTween(transform.GetChild(1).transform);
        health -= 1;
        GetComponent<AudioSource>().Play();
        GetComponent<SphereCollider>().radius = GetComponent<SphereCollider>().radius - 0.2f;
        if (health <= 0)
        {
            PuddleManagerScript.Instance.PuddleCleaned();
            Destroy(GetComponent<SphereCollider>());
            PuddleCleanTween(transform);
            return true;
        }
        else
        {
            return false;
        }
    }

    private Sequence SpawnTween(Transform _transform)
    {
        Sequence sq = DOTween.Sequence();
        sq.SetEase(Ease.OutSine);
        sq.Append(_transform.DOScale(1.1f, 0.5f));
        sq.SetEase(Ease.InSine);
        sq.Append(_transform.DOScale(1.0f, 0.2f));
        
        return sq;
    }

    private Sequence CleanStepTween(Transform _transform)
    {
        Vector3 startScale =_transform.localScale;
        Sequence sq = DOTween.Sequence();
        sq.Append(_transform.DOScale(startScale - new Vector3(0.2f, 0.2f, 0.2f), 0.2f));
        
        return sq;
    }

    private Sequence PuddleCleanTween(Transform _transform)
    {
        Sequence sq = DOTween.Sequence();
        sq.Append(_transform.DOScale(1.1f, 0.3f));
        sq.Append(_transform.DOScale(0f, 0.2f));
        sq.AppendCallback(Kill);
        
        return sq;
    }

    private void Kill()
    {
        Destroy(gameObject);
    }
}
