using System;
using System.Collections.Generic;
using UnityEngine;

public enum SubscribeType
{
    None,
    Test,
    test2,
}

public class SubscribeManager : MonoBehaviour
{
    public static SubscribeManager instance { get; private set; }

    // Action(인자 없음)과 Action<T>(인자 있음)을 모두 담기 위해 Delegate 사용
    private Dictionary<SubscribeType, Delegate> subscriptions = new Dictionary<SubscribeType, Delegate>();

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    #region 인자가 없는 구독 (Action)
    public void Subscribe(SubscribeType type, Action action)
    {
        if (IsDuplicate(type, action))
        {
            Debug.LogWarning($"[SubscribeManager] {type}에 이미 동일한 메소드가 구독되어 있습니다.\n" +
                $"중복된 메소드: {action.Method} / 타겟: {action.Target}Script");


            return;
        }

        if (subscriptions.ContainsKey(type))
                subscriptions[type] = (Action)subscriptions[type] + action;
        else
            subscriptions[type] = action;

        Debug.Log($"Subscribed to {type}");
    }

    public void Unsubscribe(SubscribeType type, Action action)
    {
        if (subscriptions.ContainsKey(type))
        {
            subscriptions[type] = (Action)subscriptions[type] - action;
            if (subscriptions[type] == null) subscriptions.Remove(type);
        }
    }

    public void Publish(SubscribeType type)
    {
        if (!subscriptions.ContainsKey(type)) return;

        var delegates = subscriptions[type].GetInvocationList();
        foreach (var d in delegates)
        {
            try
            {
                ((Action)d).Invoke();
            }
            catch (Exception e)
            {
                Debug.LogError($"[SubscribeManager] {type} 호출 중 에러 발생: {e.Message}");
            }
        }
    }
    #endregion

    #region 인자가 있는 구독 (Action<T>)
    public void Subscribe<T>(SubscribeType type, Action<T> action)
    {
        if (IsDuplicate(type, action))
        {
            Debug.LogWarning($"[SubscribeManager] {type}에 이미 동일한 메소드가 구독되어 있습니다.\n" +
                $"중복된 메소드: {action.Method} / 타겟: {action.Target}Script");
            return;
        }

        if (subscriptions.ContainsKey(type))
            subscriptions[type] = (Action<T>)subscriptions[type] + action;
        else
            subscriptions[type] = action;
    }

    public void Unsubscribe<T>(SubscribeType type, Action<T> action)
    {
        if (subscriptions.ContainsKey(type))
        {
            subscriptions[type] = (Action<T>)subscriptions[type] - action;
            if (subscriptions[type] == null) subscriptions.Remove(type);
        }
    }

    public void Publish<T>(SubscribeType type, T data)
    {
        if (subscriptions.ContainsKey(type) && subscriptions[type] is Action<T> action)
        {
            action.Invoke(data);
        }
    }
    #endregion

    private bool IsDuplicate(SubscribeType type, Delegate action)
    {
        if (!subscriptions.ContainsKey(type)) return false;

        Delegate[] invocationList = subscriptions[type].GetInvocationList();
        foreach (var existingHandler in invocationList)
        {
            if (existingHandler.Method == action.Method && existingHandler.Target == action.Target)
                return true;
        }
        return false;
    }
}