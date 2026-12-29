using Fusion;
using UnityEngine;

public struct KinematicProjectileData : INetworkStruct
{
    public bool IsFinished;
    public int FireTick;
    public Vector3 Velocity;
    public Vector3 Position;
}

