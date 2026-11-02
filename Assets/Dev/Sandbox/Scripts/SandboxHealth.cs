using OneNet;
using UnityEngine;

public class SandboxHealth : NetBehaviour
{
    private readonly NetVar<int> _health = new NetVar<int>(100);

    protected override void OnNetworkSpawned()
    {
        _health.Changed += (previous, current) =>
            Debug.Log($"[Sandbox] Player {OwnerId} health {previous} -> {current}");
    }

    private void Update()
    {
        if (IsMine && SandboxInput.Pressed(KeyCode.H)) _health.Value -= 10;
    }
}
