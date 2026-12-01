using UnityEngine;

public class CanvasCameraAssigner : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        GetComponent<Canvas>().worldCamera = GameObject.Find("Main Camera (1)").GetComponent<Camera>();
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
