using UnityEngine;

public class Test : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        SubscribeManager.instance.Subscribe(SubscribeType.Test, Tests);
        SubscribeManager.instance.Subscribe(SubscribeType.Test, Tests);
        
        SubscribeManager.instance.Subscribe<int>(SubscribeType.test2, Testss);
        SubscribeManager.instance.Subscribe<int>(SubscribeType.test2, Testss);
    }
 
    private void Tests()
    {

    }
    private void Testss(int a) { }
}
