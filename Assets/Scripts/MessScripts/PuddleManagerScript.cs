using UnityEngine;

public class PuddleManagerScript : MonoBehaviour
{
    public static PuddleManagerScript Instance;
    public GameObject prefab;
    public bool spawnedIn = false;
    public float cooldown;

    void Start()
    {
        cooldown = UnityEngine.Random.Range(60f, 120f);
    }
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        if (!DayCycle.isPaused && !spawnedIn) {
            cooldown -= Time.deltaTime;
            if (cooldown <= 0f)
            {
                float playerXPosition = GameObject.Find("Player").transform.position.x;
                GameObject newObject = Instantiate(prefab);
                newObject.transform.position = new Vector3(UnityEngine.Random.Range(15f, 32f), -0.386f, -0.142f);
                spawnedIn = true;
            }
        }
    }

    public void PuddleCleaned()
    {
        spawnedIn = false;
        cooldown = UnityEngine.Random.Range(60f, 120f);
    }

}
