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
    protected FirebaseApp app;
    [SerializeReference] PlayerData2 test;
    protected static Dictionary<string, BaseRD> RealtimeDatabaseDictionary = new Dictionary<string, BaseRD>();
    protected static Dictionary<string, BaseRTDB> RealtimeDatabaseLogic = new Dictionary<string, BaseRTDB>();

    /// </summary>
    //확인용
    [SerializeReference] protected List<BaseRTDB> m_baseRTDB = new();
    public static Dictionary<Type, FieldInfo[]> Reflection = new Dictionary<Type, FieldInfo[]>();
    public static FirebaseDatabase database;
    [SerializeReference] protected List<BaseRD> m_base = new();
    protected static Queue<Func<Task>> commandQueue = new Queue<Func<Task>>();

    // 2. 4바이트 (참조가 아닌 값 타입)
    // 현재 코드에는 4바이트 필드가 없지만, 만약 있다면 여기 배치

    private static readonly object queueLock = new();
    private static Task queueProcessor = Task.CompletedTask;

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
    protected async void init()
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
    protected Task Initialize_Dic()
    {
        var stateTypes = Assembly.GetExecutingAssembly().GetTypes()
            .Where(t => typeof(BaseRD).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);

        foreach (var type in stateTypes)
        {
            var fields = type.GetFields();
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
    protected Task Initialize_Logic_Dic()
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
            RealtimeDatabaseLogic.Add(instance.KeyName, instance);
            //리플랙션 저장용
            Reflection.Add(type, fields);
            m_baseRTDB.Add(instance);
        }
        return Task.CompletedTask;
    }
    protected static async Task ProcessQueueAsync()
    {
        // 이미 처리 중이면 중복 실행 방지 
        while (true)
        {
            Func<Task> task;

            lock (queueLock)
            {
                if (commandQueue.Count == 0)
                    return;

                task = commandQueue.Dequeue();
            }

            try
            {
                await task();
            }
            catch (Exception ex)
            {
                Debug.LogError(ex);
            }
        }
    }
    private static void StartQueueProcessor()
    {
        lock (queueLock)
        {
            if (queueProcessor.IsCompleted)
            {
                queueProcessor = ProcessQueueAsync();
            }
        }
    }
    public static async Task<T> GetClassData<T>() where T : BaseRD
    {
        var tcs = new TaskCompletionSource<T>();

        if (RealtimeDatabaseLogic.TryGetValue(RTDBType.Get.ToString(), out var logic)
            && logic is IRTDB_Get getter)
        {
            lock (queueLock)
            {
                commandQueue.Enqueue(async () =>
                {
                    try
                    {
                        T result = await getter.RealtimeDatabase_Get<T>();
                        tcs.SetResult(result);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[GetClassData] {ex}");

                        tcs.SetException(ex);
                    }
                });
            }

            StartQueueProcessor();
        }
        else
        {
            tcs.SetResult(null);
        }

        return await tcs.Task;
    }
 
    public static async Task<bool> SetClassData<T>(T Data) where T : BaseRD
    {
        var tcs = new TaskCompletionSource<bool>();

        if (RealtimeDatabaseLogic.TryGetValue(RTDBType.Set.ToString(), out var logic)
            && logic is IRTDB_Set setter)
        {
            lock (queueLock)
            {
                commandQueue.Enqueue(async () =>
                {
                    try
                    {
                        bool result = await setter.RealtimeDatabase_Set(Data);

                        if (!result)
                            throw new Exception($"{typeof(T).Name} 데이터 저장 실패");

                        tcs.SetResult(true);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"SetClassData 오류 : {ex}");
                        tcs.SetException(ex);
                    }
                });
            }

            StartQueueProcessor();

            return await tcs.Task;
        }

        return false;
    }
    public static async Task<bool> UpdateClassData<T>(T partialData) where T : BaseRD
    {
        var tcs = new TaskCompletionSource<bool>();

        if (RealtimeDatabaseLogic.TryGetValue(RTDBType.Update.ToString(), out var logic)
            && logic is IRTDB_Update updater)
        {
            lock (queueLock)
            {
                commandQueue.Enqueue(async () =>
                {
                    try
                    {
                        await updater.RealtimeDatabase_Update(partialData);

                        tcs.SetResult(true);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"UpdateClassData 오류 : {ex}");
                        tcs.SetException(ex);
                    }
                });
            }

            StartQueueProcessor();

            return await tcs.Task;
        }

        return false;
    }
    public static async Task DeleteClassData<T>() where T : BaseRD
    {
        var tcs = new TaskCompletionSource<bool>();

        if (RealtimeDatabaseLogic.TryGetValue(RTDBType.Delete.ToString(), out var logic)
            && logic is IRTDB_Delete deleter)
        {
            lock (queueLock)
            {
                commandQueue.Enqueue(async () =>
                {
                    try
                    {
                        await deleter.RealtimeDatabase_Delete<T>();

                        tcs.SetResult(true);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"DeleteClassData 오류 : {ex}");
                        tcs.SetException(ex);
                    }
                });
            }

            StartQueueProcessor();

            await tcs.Task;
        }
    }
    public static async Task ValueChangedEvent<T>(Action callback) where T : BaseRD
    {
        if (RealtimeDatabaseLogic.TryGetValue(RTDBType.Listen.ToString(), out var logic) && logic is IRTDB_Listen listener)
        {
            try
            {
                await listener.RealtimeDatabase_ValueChanageAddListen<T>(callback);
            }
            catch (Exception ex) { Debug.LogError($"ValueChangedEvent 오류: {ex.Message}"); }
        }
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

