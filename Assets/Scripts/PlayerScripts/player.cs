using System.Collections;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.InputSystem.InputAction;

public class player : MonoBehaviour
{
    public float speed;
    public float slowedCoefficient = 1.0f;
    public bool inPuddle = false;
    public float groundDist;
    public float x = 0;
    public float y = 0;


    public LayerMask ground;
    public Rigidbody rb;
    public SpriteRenderer sr;
    static public bool freeze = false;
    public PlayerThings inputActions;
    public GameObject playerObj;
    public  bool buttonBufferPress = false;
    public  bool buttonBuffer = false;
    public float buttonBufferTimer = 0.1f;
    public float nextAllowedClickTime;
    [SerializeField] public AudioClip[] talkingSounds;
    public AudioClip bubbleSound;
    public AudioClip failQuestSound;
    public AudioClip completeQuestSound;
    public Animator animator;


    private void Awake()
    {
        inputActions = new PlayerThings();

        inputActions.Player.Move.performed += OnMove;
        inputActions.Player.Move.canceled += OnMove;
        inputActions.Player.Interact.performed += OnInteract;
    }

    private void OnEnable()
    {
        inputActions.Enable();
    }

    private void OnDisable()
    {
        inputActions.Disable();
    }
    void Start()
    {
        rb = GetComponent<Rigidbody>();
        playerObj = gameObject;
    }

    void Update()
    {
        if (!freeze)
        {
            RaycastHit hit;
            Vector3 castPos = transform.position;
            castPos.y += 1;
            if (Physics.Raycast(castPos, -transform.up, out hit, Mathf.Infinity, ground))
            {
                if (hit.collider != null)
                {
                    Vector3 movePos = transform.position;
                    movePos.y = hit.point.y + groundDist;
                    transform.position = movePos;
                }
            }

            Vector3 moveDir = new Vector3(x, 0, y);
            rb.linearVelocity = moveDir * (inputActions.Player.Sprint.IsPressed() ? speed * 1.5f : speed) * slowedCoefficient;

            if (inputActions.Player.Clean.WasPressedThisFrame() && inPuddle)
            {
                Clean();
            }

            if (x != 0 && x > 0)
            {
                sr.flipX = true;
            }
            else if (x != 0 && x < 0)
            {
                sr.flipX = false;
            }
        }
        else
        {
            rb.linearVelocity = Vector3.zero;
        }
        if (buttonBufferPress)
        {
            WaitForButtonBuffer();
        }
        if( x == 0){
            animator.SetBool("canWalk", false);
        }
    }
    public void OnMove(CallbackContext ctx)
    {
        Vector2 input;
        if (DayCycle.isPaused)
        {
            input = new Vector2(0f, 0f);
            x = input.x;
            return;
        }
        input = ctx.ReadValue<Vector2>();

        x = input.x;
        animator.SetBool("canWalk", true);
    }
    public void OnInteract(CallbackContext ctx)
    {
        Debug.Log("interact clicked");

        playerObj.GetComponent<Interact>().OnInteract();
        
        buttonBufferPress = true;
    }

    public void WaitForButtonBuffer()
    {
        if(!buttonBuffer)
            StartCoroutine(Wait1Sec());
    }

    public void TalkingSound() {
        gameObject.GetComponent<AudioSource>().PlayOneShot(talkingSounds[UnityEngine.Random.Range(0, talkingSounds.Length-1)]);
    }

    public void PlayFailSound()
    {
        GetComponent<AudioSource>().PlayOneShot(failQuestSound);
    }

    public void PlaySucceedSound()
    {
        GetComponent<AudioSource>().PlayOneShot(completeQuestSound);
    }

    public void Clean()
    {
        GameObject closestPuddle = null;
        GameObject[] puddles = GameObject.FindGameObjectsWithTag("Puddle");
        float minDistance = 100f;
        foreach (GameObject puddle in puddles)
        {
            float puddleDistance = Vector3.Distance(puddle.transform.position, transform.position);

            if (puddleDistance < minDistance) 
            {
                minDistance = puddleDistance;
                closestPuddle = puddle;
            }
        }
        
        if (closestPuddle != null) 
        {
            bool puddleCleaned = closestPuddle.GetComponent<PuddleScript>().Shrink();
            if (puddleCleaned) slowedCoefficient = 1f;
        }
    }

    public 

    IEnumerator Wait1Sec()
    {
        float elapsedTime = 0f;
        float duration = buttonBufferTimer;



        while (elapsedTime < duration)
        {
            buttonBuffer = true;
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        buttonBuffer = false;
        buttonBufferPress = false;
        Debug.Log("button should buffer");
    }
}
