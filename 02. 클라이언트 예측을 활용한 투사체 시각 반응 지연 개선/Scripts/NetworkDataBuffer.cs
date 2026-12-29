using System.Collections;
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.Events;
using Zenject;

public abstract class NetworkDataBuffer<TData, TView> : NetworkBehaviour
    where TData : INetworkStruct
    where TView : IBufferView<TData>
{
    // 링 버퍼
    protected Dictionary<int, ViewEntry> _views = new(256);
    protected List<int> _finishedViews = new(128);
    protected abstract NetworkArray<TData> _dataBuffer { get; }
    [Networked] protected int _dataCount { get; set; }


    // 유니티 및 퓨전 생명주기 ㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡㅡ
    public override void Render()
    {
        if (Runner.Mode == SimulationModes.Server)
            return;
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        int count = 0;
        int nullCount = 0;
        foreach (var entry in _views.Values)
        {
            if (entry == null) { nullCount++; continue; }
            ReturnEntry(entry);
            count++;
        }
        _views.Clear();
        _finishedViews.Clear();

        Debug.Log($"[{GetType()}] : Despawned - Returned {count} views, {nullCount} null entries.");
    }

    public void AddData(TData data)
    {
        int dataIndex = _dataCount % _dataBuffer.Length;
        _dataBuffer.Set(dataIndex, data);

        _dataCount++;
    }
    protected abstract TView GetView(TData data);
    protected abstract void ReturnView(TView view);
    protected void ReturnEntry(ViewEntry entry)
    {
        ReturnView(entry.View);
        Pool.Return(entry);
    }

    protected class ViewEntry
    {
        public TView View;
        public TData LastData;
    }
}
