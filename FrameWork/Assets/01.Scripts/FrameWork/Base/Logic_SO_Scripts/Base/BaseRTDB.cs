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
public abstract class BaseRTDB 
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
    public virtual Task ExecuteRealtimeDatabaseLogic<T>() { return Task.CompletedTask; }
    public virtual Task ExecuteRealtimeDatabaseLogic<T>(T data) { return Task.CompletedTask; }
}
