using Firebase;
using Firebase.Database;
using Firebase.Extensions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

using UnityEngine;


public class RDManager : MonoBehaviour
{
    public static RDManager Instance { get; private set; }
    private FirebaseApp app;
    [SerializeReference] PlayerData2 test;
    private static Dictionary<string, BaseRD> RealtimeDatabaseDictionary = new Dictionary<string, BaseRD>();
    private static Dictionary<RTDBType, BaseRTDB> RealtimeDatabaseLogic= new Dictionary<RTDBType, BaseRTDB>();
    //확인용
    [SerializeReference] private List<BaseRTDB> m_baseRTDB = new();
    public static Dictionary<Type, FieldInfo[]> Reflection = new Dictionary<Type, FieldInfo[]>();
    public static FirebaseDatabase database;
    [SerializeReference] private List<BaseRD> m_base = new();
    private static Queue<Func<Task>> commandQueue = new Queue<Func<Task>>();

    // 2. 4바이트 (참조가 아닌 값 타입)
    // 현재 코드에는 4바이트 필드가 없지만, 만약 있다면 여기 배치

    // 3. 1바이트 (bool 등)
    private static bool _isProcessing = false;

    void Awake()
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
        init();
    }
    private async void init()
    {
        // ContinueWith 대신 직접 await 사용
        var dependencyStatus = await FirebaseApp.CheckAndFixDependenciesAsync();

        if (dependencyStatus == DependencyStatus.Available)
        {
            app = FirebaseApp.DefaultInstance;
            database = FirebaseDatabase.DefaultInstance;

            await Initialize_Dic();
            await Initialize_Logic_Dic(); 
        }
        else
        {
            Debug.LogError($"Firebase 초기화 실패: {dependencyStatus}");
        }
    } 
    private  Task Initialize_Dic()
    {
        var stateTypes = Assembly.GetExecutingAssembly().GetTypes()
            .Where(t => typeof(BaseRD).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);

        foreach (var type in stateTypes)
        {
            var fields=type.GetFields();
            // 1. 객체 생성
            BaseRD instance = (BaseRD)System.Activator.CreateInstance(type);

            // 2. 초기화 (각 클래스에서 정의한 로직 실행)
            instance.init();
           
            // 3. 딕셔너리에 추가 (Key를 클래스 이름으로 설정)
            RealtimeDatabaseDictionary.Add(instance.classType, instance);
            //리플랙션 저장용
            Reflection.Add(type, fields);
            m_base.Add(instance);
        }
        return Task.CompletedTask;
    }
    private Task Initialize_Logic_Dic()
    {
        var stateTypes = Assembly.GetExecutingAssembly().GetTypes()
            .Where(t => typeof(BaseRTDB).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);

        foreach (var type in stateTypes)
        {
            var fields = type.GetFields();
            // 1. 객체 생성
            var instance = (BaseRTDB)System.Activator.CreateInstance(type);

            // 2. 초기화 (각 클래스에서 정의한 로직 실행)
            instance.init(RealtimeDatabaseDictionary, commandQueue);

            // 3. 딕셔너리에 추가 (Key를 클래스 이름으로 설정)
            RealtimeDatabaseLogic.Add(instance.m_RTDBType, instance);
            //리플랙션 저장용
            Reflection.Add(type, fields);
            m_baseRTDB.Add(instance);
        }
        return Task.CompletedTask;
    }

    private static async Task ProcessQueueAsync()
    {
        // 이미 처리 중이면 중복 실행 방지
        if (_isProcessing) return;
        _isProcessing = true;

        // 큐에 데이터가 1개 이상 있으면 전부 꺼내서 처리
        while (commandQueue.Count > 0)
        {
            var taskFunc = commandQueue.Dequeue();
            try
            {
                // 각 작업을 순차적으로 실행
                await taskFunc();
            }
            catch (Exception ex)
            {
                Debug.LogError($"큐 작업 수행 중 오류 발생: {ex.Message}");
            }
        }

        _isProcessing = false;
    }

    public static void ValueChangedEvent<T>(Action callback) where T : BaseRD
    {
        string classType = typeof(T).FullName;
        if (!RealtimeDatabaseDictionary.TryGetValue(classType, out var instance))
        {
            Debug.LogError($"{classType}에 해당하는 데이터 인스턴스를 찾을 수 없습니다.");
            return;
        }
        var m_root = instance.document;

        EventHandler<ValueChangedEventArgs> wrapper = (sender, args) =>
        {
            // 여기에서 필요하다면 args를 파싱해서 데이터를 처리할 수도 있습니다.
            callback.Invoke();
        };

        m_root.ValueChanged += wrapper;
    }
    //테스트Delete
    public async Task DeleteClassData<T>() where T : BaseRD
    {
        try
        {
            await RealtimeDatabaseLogic[RTDBType.Delete].RealtimeDatabase_Delete<T>();
            _ = ProcessQueueAsync();
        }
        catch (Exception ex)
        {
            Debug.LogError($"DeleteClassData 실행 중 오류 발생: {ex.Message}");
        }
    }

    public async Task<T> GetClassData<T>() where T : BaseRD
    {
        try
        {
             var value=await RealtimeDatabaseLogic[RTDBType.Get].RealtimeDatabase_Get<T>();
             return value;
        }
        catch (Exception ex)
        {
            Debug.LogError($"GetClassData 실행 중 오류 발생: {ex.Message}");
        }
        return null;
    }
    public async Task<bool> SetClassData<T>(T Data) where T : BaseRD
    {
        try
        {
            var flag=await RealtimeDatabaseLogic[RTDBType.Set].RealtimeDatabase_Set<T>(Data);
            if (flag==false) { Debug.LogError($"{typeof(T).FullName} 데이터 설정 실패");return false; }
            _ = ProcessQueueAsync();
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError($"SetClassData 실행 중 오류 발생: {ex.Message}");
            return false;
        }
    }
    public async Task<bool> UpdateClassData<T>(T partialData) where T : BaseRD
    {
        try
        {
            await RealtimeDatabaseLogic[RTDBType.Update].RealtimeDatabase_Update<T>(partialData);
            _ = ProcessQueueAsync();
        }
        catch (Exception ex)
        {
            Debug.LogError($"UpdateClassData 실행 중 오류 발생: {ex.Message}");
            return false;
        }
        return true;
    }

    [ContextMenu("Test Update")]
    private async void TestUpdate()
    {
        var data = new PlayerData2();
        data.age = 27;
        data.names = "업데이트 테스트";
        await UpdateClassData<PlayerData2>(data);
    }
    [ContextMenu("Test Set")]
    private async void TestSet()
    {
        var data = new PlayerData2();
        data.age = 26;
        data.names = "테스트";
        data.mdata = new PlayerData();
        data.mdata.age = 30;
        data.mdata.names = "서브테스트";
        await SetClassData<PlayerData2>(data);
    }
    //테스트Get
    [ContextMenu("Test Get")]
    private async void TestGet()
    {
        test = await RealtimeDatabaseLogic[RTDBType.Get].RealtimeDatabase_Get<PlayerData2>();
    }
    [ContextMenu("Test Delete")]
    private async void TestDelete()
    {
        await DeleteClassData<PlayerData2>();
    }
}
/*
Assembly.GetExecutingAssembly()
현재 코드가 실행되고 있는 어셈블리(쉽게 말해 현재 프로젝트의 컴파일된 코드 파일 전체)를 가져옵니다.
///
.GetTypes()
해당 어셈블리 안에 정의된 모든 클래스, 인터페이스, 구조체 등 모든 타입의 목록을 배열 형태로 가져옵니다.
///
.Where(...) (필터링 조건)
가져온 모든 타입 중에서 우리가 원하는 것들만 추려내는 작업입니다.

typeof(BaseRD).IsAssignableFrom(t): 
타입 t가 BaseRD를 상속받았거나(또는 구현했거나), 
자기 자신(BaseRD)인지 확인합니다. 즉, "BaseRD의 자식 클래스인가?"를 묻는 것입니다.
///
!t.IsInterface: 인터페이스는 인스턴스를 만들 수 없으므로 제외합니다.
///
!t.IsAbstract: 추상 클래스는 직접 인스턴스화할 수 없으므로 제외합니다. (상속용으로만 존재하는 클래스 필터링)


*/

