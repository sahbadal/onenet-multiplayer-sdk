using OneNet;
using UnityEngine;

public class SandboxMover : NetBehaviour
{
    [SerializeField] private float speed = 4f;

    protected override void OnNetworkSpawned() =>
        Debug.Log($"[Sandbox] Avatar spawned for player {OwnerId}, mine: {IsMine}");

    private void Update()
    {
        if (!IsMine) return;

        float x = Axis(KeyCode.D, KeyCode.A);
        float z = Axis(KeyCode.W, KeyCode.S);
        transform.position += new Vector3(x, 0f, z) * (speed * Time.deltaTime);
    }

    private static float Axis(KeyCode positive, KeyCode negative) =>
        (SandboxInput.Held(positive) ? 1f : 0f) - (SandboxInput.Held(negative) ? 1f : 0f);
}
