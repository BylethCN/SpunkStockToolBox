using UnityEngine;

namespace SpunkStockToolBox;

internal sealed class SprintController
{
    private const float LookupInterval = 0.5f;

    private CharacterMovement _movement;
    private bool _sprinting;
    private float _baseSpeed;
    private float _baseMouse;
    private float _nextLookupTime;

    internal void OnSceneLoaded()
    {
        Stop();
        _movement = Object.FindObjectOfType<CharacterMovement>();
        _nextLookupTime = Time.unscaledTime + LookupInterval;
    }

    internal void Tick()
    {
        if (!ToolBoxPlugin.SprintEnabled.Value)
        {
            Stop();
            return;
        }

        if (_movement == null)
        {
            _sprinting = false;
            if (Time.unscaledTime < _nextLookupTime)
            {
                return;
            }

            _nextLookupTime = Time.unscaledTime + LookupInterval;
            _movement = Object.FindObjectOfType<CharacterMovement>();
            if (_movement == null)
            {
                return;
            }
        }

        bool held = Input.GetKey(ToolBoxPlugin.SprintKey.Value);
        if (held)
        {
            if (!_sprinting)
            {
                Start();
            }
            else
            {
                // Apply live config adjustments made via F1 ConfigurationManager while sprinting.
                _movement.playerSpeed = _baseSpeed * ToolBoxPlugin.SpeedMultiplier.Value;
                _movement.mouseSpd = ToolBoxPlugin.CameraSpeed.Value;
            }
        }
        else if (_sprinting)
        {
            Stop();
        }
    }

    internal void Dispose()
    {
        Stop();
        _movement = null;
    }

    private void Start()
    {
        _baseSpeed = _movement.playerSpeed;
        _baseMouse = _movement.mouseSpd;
        _movement.playerSpeed = _baseSpeed * ToolBoxPlugin.SpeedMultiplier.Value;
        _movement.mouseSpd = ToolBoxPlugin.CameraSpeed.Value;
        _sprinting = true;
    }

    private void Stop()
    {
        if (!_sprinting)
        {
            return;
        }

        if (_movement != null)
        {
            _movement.playerSpeed = _baseSpeed;
            _movement.mouseSpd = _baseMouse;
        }

        _sprinting = false;
    }
}
