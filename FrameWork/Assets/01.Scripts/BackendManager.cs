using Firebase;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BackendManager : MonoBehaviour
{
    public static BackendManager Instance { get; private set; }

    private FirebaseApp app;
    public static FirebaseApp App => Instance.app;

    private FirebaseAuth auth;
    public static FirebaseAuth Auth => Instance.auth;

    private FirebaseDatabase database;
    public static FirebaseDatabase Database => Instance.database;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            if (task.Result == DependencyStatus.Available)
            {
                // Create and hold a reference to your FirebaseApp,
                // where app is a Firebase.FirebaseApp property of your application class.
                app = FirebaseApp.DefaultInstance;
                auth = FirebaseAuth.DefaultInstance;
                var database = FirebaseDatabase.DefaultInstance;
                _ = RDManager.Instance.init(database);

                // Set a flag here to indicate whether Firebase is ready to use by your app.
                Debug.Log("Firebase dependencies check success");
            }
            else
            {
                Debug.LogError($"Could not resolve all Firebase dependencies: {task.Result}");
                // Firebase Unity SDK is not safe to use here.
                app = null;
                auth = null;
                database = null;
            }
        });
    }
    public void set()
    {
        DatabaseReference root = BackendManager.Database.RootReference;
        var data = root.Child("string");
        root.Child("User").Child("UserData1").Child("Name").SetValueAsync ("TEXT");
        root.Child("User").Child("UserData2").Child("Name").SetValueAsync("TEXT");
        // 기본 자료형을 통한 저장
        //root.Child("string").SetValueAsync("텍스트");
        //root.Child("long").SetValueAsync(10);
        //root.Child("double").SetValueAsync(3.14);
        //root.Child("bool").SetValueAsync(true);

        //// List 자료구조를 통한 순차 저장
        //List<string> list = new List<string>() { "첫번째", "두번째", "세번째" };
        //root.Child("List").SetValueAsync(list);

        //// Dictionary 자료구조를 통한 키&값 저장
        //Dictionary<string, object> dictionary = new Dictionary<string, object>()
        // {
        //    { "stringKey", "텍스트" },
        //    { "longKey", 10 },
        //    { "doubleKey", 3.14 },
        //    { "boolKey", true },
        // };
        //root.Child("Dictionary").SetValueAsync(dictionary);
    }
}