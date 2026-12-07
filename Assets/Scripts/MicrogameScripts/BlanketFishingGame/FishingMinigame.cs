using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.InputSystem.InputAction;

public class FishingMinigame : MonoBehaviour
{
    [Header("Setup References")]
    //The catching bar is the green bar that you put ontop of the fish to catch it
    [SerializeField] private GameObject catchingbar;
    private Vector3 catchingBarLoc;
    private Rigidbody2D catchingBarRB;

    //This is the fish on the UI that you are chasing to catch
    [SerializeField] private GameObject fishBar;
    public GameObject fish;
    private Blanket fishTrigger; //Reference to this script on the fish
    private bool inTrigger = false; //Whether or not the fish is inside the "catchingbar"

    private float catchPercentage = 0f; //0-100 how much you have caught the fish
    [SerializeField] private Slider catchProgressBar;

    [SerializeField] private float catchMultiplier = 10f; //Higher means catch fish faster x
    [SerializeField] private float catchingForce; //How much force to push the catchingbar up by
    public PlayerThings inputActions;
    public GameObject gameUI;
    public MicrogameId gameID = MicrogameId.BlanketGame;
    void Awake()
    {
        inputActions = new PlayerThings();

        inputActions.UI.leftMouseButton.performed += OnClick;
    }
    private void OnEnable()
    {
        inputActions.Enable();
    }
    private void OnDisable()
    {
        inputActions.Disable();
    }
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        catchingBarRB = catchingbar.GetComponent<Rigidbody2D>(); //Get reference to the Rigidbody on the catchingbar
        catchingBarLoc = catchingbar.GetComponent<RectTransform>().localPosition; //Use this to reset the catchingbars position to the bottom of the "water"
    }

    // Update is called once per frame
    void Update()
    {

        if (inputActions.UI.LineSkip.IsPressed())
        {
            catchingBarRB.AddForce(Vector2.up * catchingForce, ForceMode2D.Impulse); //Add force to lift the bar
        }
        //If the fish is in our trigger box
        if (inTrigger)
        {
            catchPercentage += catchMultiplier * Time.deltaTime;
        }
        else
        {
            catchPercentage -= catchMultiplier * Time.deltaTime;
        }


        //Clamps our percentage between 0 and 100
        catchPercentage = Mathf.Clamp(catchPercentage, 0, 100);
        catchProgressBar.value = catchPercentage;

        var fishColor = Color.Lerp(Color.black, Color.white, Map(0, 100, 0, 1, catchPercentage));
	    fish.GetComponent<Image>().color = fishColor;

        if (catchPercentage >= 100)
        { //Fish is caught if percentage is full
            catchPercentage = 0;
            WinGame();
        }
    }

    public void FishInBar() {
	    inTrigger = true;
    }
    
	//Called from the FishingMinigame_FishTrigger script
    public void FishOutOfBar() {
	    inTrigger = false;
    }

    //Called when the catchpercentage hits 100
    public void WinGame()
    {
        QuestController.Instance.CompleteMicrogame(gameID);
        Interact.SetInteractionLock(false);
        player.freeze = false;
        gameUI.SetActive(false);
        catchingbar.transform.localPosition = catchingBarLoc; //Reset the catching bars position
        foreach (MicroGameStart gameStart in
        FindObjectsByType<MicroGameStart>(FindObjectsSortMode.None))
        {
            if (gameStart.gameID == gameID)
            {
                gameStart.ResetInteraction();
                break;
            }
        }
    }
    public void LoseGame()
    {
        
    }
    public void StartGame()
    {
        Interact.SetInteractionLock(true);
        player.freeze = true;
        gameUI.SetActive(true);

    }

    void OnClick(CallbackContext ctx)
    {
        
        Debug.Log("Bar should go up");
    }
    private float Map(float a, float b, float c, float d, float x) {
	    return (x - a) / (b - a) * (d - c) + c;
    }
    
}
