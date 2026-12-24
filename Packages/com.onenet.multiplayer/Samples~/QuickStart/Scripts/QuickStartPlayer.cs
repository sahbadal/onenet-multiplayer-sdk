using OneNet;
using UnityEngine;

public class QuickStartPlayer : NetBehaviour
{
    [SerializeField] private float speed = 5f;

    private readonly NetVar<Color> _color = new NetVar<Color>(Color.white);
    private Renderer _renderer;

    protected override void OnNetworkSpawned()
    {
        _renderer = GetComponentInChildren<Renderer>();
        _color.Changed += (_, color) => ApplyColor(color);

        if (IsMine) _color.Value = RandomColor();
        ApplyColor(_color.Value);
    }

    private void Update()
    {
        if (!IsMine) return;

        float x = Axis(KeyCode.D, KeyCode.A);
        float z = Axis(KeyCode.W, KeyCode.S);
        transform.position += new Vector3(x, 0f, z) * (speed * Time.deltaTime);

        if (QuickStartInput.Pressed(KeyCode.C)) _color.Value = RandomColor();
    }

    private void ApplyColor(Color color)
    {
        if (_renderer != null) _renderer.material.color = color;
    }

    private static float Axis(KeyCode positive, KeyCode negative) =>
        (QuickStartInput.Held(positive) ? 1f : 0f) - (QuickStartInput.Held(negative) ? 1f : 0f);

    private static Color RandomColor() => Random.ColorHSV(0f, 1f, 0.6f, 1f, 0.8f, 1f);
}
