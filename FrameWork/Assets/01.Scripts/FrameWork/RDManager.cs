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
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEditor.ShaderGraph.Internal.KeywordDependentCollection;

public class RDManager : MonoBehaviour
{
    public static RDManager Instance { get; private set; }
    private FirebaseApp app;
    [SerializeReference] PlayerData2 test;
    private Dictionary<string, BaseRD> RealtimeDatabaseDictionary = new Dictionary<string, BaseRD>();
    private Dictionary<RTDBType, BaseRTDB> RealtimeDatabaseLogic= new Dictionary<RTDBType, BaseRTDB>();
    //확인용
    [SerializeReference] private List<BaseRTDB> m_baseRTDB = new();
    private Dictionary<Type, FieldInfo[]> Reflection = new Dictionary<Type, FieldInfo[]>();
    public FirebaseDatabase database;
    [SerializeReference] private List<BaseRD> m_base = new();
    private Queue<Func<Task>> commandQueue = new Queue<Func<Task>>();

    // 2. 4바이트 (참조가 아닌 값 타입)
    // 현재 코드에는 4바이트 필드가 없지만, 만약 있다면 여기 배치

    // 3. 1바이트 (bool 등)
    private bool _isProcessing = false;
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
            var pData = new PlayerData2();
    
            pData.names = "SadSmile";
            pData.age = 26;
            pData.mdata = new();
            pData.mdata.names = "서브";

            for (int i = 0; i < 10; i++)
            {
                pData.testString.Add(i.ToString());
            }
            await SetClassData<PlayerData2>(pData);
            test = await GetClassData<PlayerData2>();
            var data2= new PlayerData2();
          
            data2.names = "테스트";
            data2.age = 18;
            
           await UpdateClassData<PlayerData2>(data2);
         
          
        }
        else
        {
            Debug.LogError($"Firebase 초기화 실패: {dependencyStatus}");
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

    private Task Initialize_Dic()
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

    public   async Task<T> GetClassData<T>() where T : class
    {
        string classType = typeof(T).FullName;
        if (!RealtimeDatabaseDictionary.TryGetValue(classType, out var instance))
        {
            Debug.LogError($"{classType} 인스턴스를 찾을 수 없습니다.");
            return default;
        }

        var m_root =  database.RootReference;
        foreach (string path in instance.Paths)
        {
            if (!string.IsNullOrEmpty(path))
                m_root = m_root.Child(path);
        }

        DataSnapshot snapshot = await m_root.GetValueAsync();

        if (snapshot == null || !snapshot.Exists)
        {
            Debug.LogWarning("데이터가 없습니다.");
            return default;
        }

        string json = snapshot.GetRawJsonValue();

        try
        {
            return JsonConvert.DeserializeObject<T>(json);
        }
        catch (Exception e)
        {
            Debug.LogError($"Json 역직렬화 실패\n{e}");
            return default;
        }
    }
    public async Task SetClassData<T>(T Data) where T : BaseRD
    {
        string classType = typeof(T).FullName;
        if (!RealtimeDatabaseDictionary.TryGetValue(classType, out var instance))
        {
            Debug.LogError($"{classType}에 해당하는 데이터 인스턴스를 찾을 수 없습니다.");
            return;
        }

        // 경로 설정
        var m_root = database.RootReference;
        foreach (string path in instance.Paths)
        {
            if (!string.IsNullOrEmpty(path)) m_root = m_root.Child(path);
        }

        commandQueue.Enqueue(async () =>
        {
            string json = JsonConvert.SerializeObject(Data);
            await m_root.SetRawJsonValueAsync(json);
            //await m_root.SetValueAsync(dic);
            Debug.Log("구조적 저장 완료");
        });
        _ = ProcessQueueAsync(); // 큐 실행
      
    }
    public async Task DeleteClassData<T>() where T : BaseRD
    {
        string classType = typeof(T).FullName;
        if (!RealtimeDatabaseDictionary.TryGetValue(classType, out var instance))
        {
            Debug.LogError($"{classType}에 해당하는 데이터 인스턴스를 찾을 수 없습니다.");
            return;
        }
        var m_root = database.RootReference;
        foreach (string path in instance.Paths)
        {
            if (!string.IsNullOrEmpty(path)) m_root = m_root.Child(path);
        }
        commandQueue.Enqueue(async () =>
        {
            await  m_root.SetValueAsync(null);
        });
        _ = ProcessQueueAsync();

    }
    //테스트
    public async Task TestDeleteClassData<T>() where T : BaseRD
    {
        try
        {
            await RealtimeDatabaseLogic[RTDBType.Delete].ExecuteRealtimeDatabaseLogic<T>();
            _ = ProcessQueueAsync();
        }
        catch (Exception ex)
        {
            Debug.LogError($"DeleteClassData 실행 중 오류 발생: {ex.Message}");
        }
    }
    [ContextMenu("Test Delete")]
    private async void TestDelete()
    {
        await TestDeleteClassData<PlayerData2>();
    }
    public async Task UpdateClassData<T>(T partialData) where T : BaseRD
    {
        string classType = typeof(T).FullName;
        if (!RealtimeDatabaseDictionary.TryGetValue(classType, out var instance))
        {
            Debug.LogError($"{classType}에 해당하는 데이터 인스턴스를 찾을 수 없습니다.");
            return;
        }

        if (!Reflection.TryGetValue(typeof(T), out FieldInfo[] fields))
        {
            Debug.LogError("필드 정보를 찾을 수 없습니다.");
            return;
        }

        var updateDict = new Dictionary<string, object>();

        foreach (var field in fields)
        {
            object value = field.GetValue(partialData);

            // null이면 스킵
            if (value == null)
                continue;

            // List 처리
            if (value is System.Collections.IList list)
            {
                if (list.Count > 0)
                {
                    updateDict[field.Name] = value;
                }
                continue;
            }

            Type valueType = value.GetType();

            // string 제외 사용자 정의 클래스 처리
            if (valueType.IsClass && valueType != typeof(string))
            {
                
                var jObject = JObject.FromObject(value);
                var dict = jObject.ToObject<Dictionary<string, object>>();
                updateDict[field.Name] = dict;
                 
            }
            else
            {
                // int, float, bool, enum 등
                updateDict[field.Name] = value;
            }
        }

        if (updateDict.Count == 0)
            return;

        var m_root = database.RootReference;
        foreach (string path in instance.Paths)
        {
            if (!string.IsNullOrEmpty(path))
                m_root = m_root.Child(path);
        }

        commandQueue.Enqueue(async () =>
        {
            
            await m_root.UpdateChildrenAsync(updateDict);
            Debug.Log($"{classType} 업데이트 완료");
        });

        _ = ProcessQueueAsync();
    }
    private async Task ProcessQueueAsync()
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

    public void ValueChangedEvent<T>(Action callback) where T : BaseRD
    {
        string classType = typeof(T).FullName;
        if (!RealtimeDatabaseDictionary.TryGetValue(classType, out var instance))
        {
            Debug.LogError($"{classType}에 해당하는 데이터 인스턴스를 찾을 수 없습니다.");
            return;
        }
        var m_root = database.RootReference;
        foreach (string path in instance.Paths)
        {
            if (!string.IsNullOrEmpty(path)) m_root = m_root.Child(path);
        }

        EventHandler<ValueChangedEventArgs> wrapper = (sender, args) =>
        {
            // 여기에서 필요하다면 args를 파싱해서 데이터를 처리할 수도 있습니다.
            callback.Invoke();
        };

        m_root.ValueChanged += wrapper;
    }
}
