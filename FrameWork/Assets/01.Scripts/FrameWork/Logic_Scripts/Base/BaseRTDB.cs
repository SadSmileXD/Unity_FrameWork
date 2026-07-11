using Firebase.Database;
using JetBrains.Annotations;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

[System.Serializable]
public enum RTDBType
{
    None,
    Get,
    Set,
    Update,
    Delete,
    Listen,
}

[System.Serializable]
public  class BaseRTDB 
{
    public RTDBType m_RTDBType;
    protected Dictionary<string, BaseRD> m_RealtimeDatabaseDictionary;
    protected Queue<Func<Task>> commandQueue = new Queue<Func<Task>>();
    protected FirebaseDatabase database;
    public virtual void init(Dictionary<string, BaseRD> m_dic, Queue<Func<Task>> m_queue)
    {
        m_RealtimeDatabaseDictionary = m_dic;
        commandQueue = m_queue;
        database = FirebaseDatabase.DefaultInstance;
    }
    public virtual Task RealtimeDatabase_Delete<T>() 
    { 
        print(); 
        return Task.CompletedTask; 
    }
    public virtual Task<T> RealtimeDatabase_Get<T>() 
    {
        print(); 
        return Task.FromResult(default(T));
    }
    public virtual Task<bool> RealtimeDatabase_Set<T>(T data)
    { 
        print(); 
        return Task.FromResult(false); 
    }
    public virtual Task<bool> RealtimeDatabase_Update<T>(T data) 
    {
        print(); 
        return Task.FromResult(false); 
    }
    public virtual Task<bool> RealtimeDatabase_ValueChanageAddListen<T>(Action fun) 
    { 
        print(); 
        return Task.FromResult(false); 
    }
    protected void print()
    {
        Debug.Log("잘못 호출됐습니다. 확인 바람");
    }
}
