using OneNet;
using UnityEngine;

public class SandboxSpinner : NetBehaviour
{
    private Renderer _renderer;

    protected override void OnNetworkSpawned()
    {
        _renderer = GetComponent<Renderer>();
        UpdateColor();
        Debug.Log($"[Sandbox] Box spawned, owner: {OwnerId}, mine: {IsMine}");
    }

    protected override void OnOwnerChanged(int previousOwner, int newOwner)
    {
        UpdateColor();
        Debug.Log($"[Sandbox] Box owner changed {previousOwner} -> {newOwner}");
    }

    private void Update()
    {
        if (IsMine) transform.Rotate(0f, 90f * Time.deltaTime, 0f);
    }

    private void UpdateColor()
    {
        if (_renderer != null) _renderer.material.color = IsMine ? Color.green : Color.red;
    }
}
