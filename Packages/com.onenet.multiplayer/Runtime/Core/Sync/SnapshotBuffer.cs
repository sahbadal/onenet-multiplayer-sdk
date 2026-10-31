using System;
using System.Collections.Generic;

namespace OneNet
{
    internal sealed class SnapshotBuffer
    {
        private const int Capacity = 32;
        private const double ResyncThreshold = 0.5;
        private const double DriftCorrection = 0.05;

        private readonly List<TransformSnapshot> _snapshots = new List<TransformSnapshot>(Capacity);
        private double _playbackTime;
        private bool _hasPlayback;

        public int Count => _snapshots.Count;

        public void Add(in TransformSnapshot snapshot)
        {
            if (_snapshots.Count > 0 && snapshot.Time <= _snapshots[_snapshots.Count - 1].Time) return;

            if (snapshot.Has(TransformSnapshot.IsTeleport))
            {
                _snapshots.Clear();
                _hasPlayback = false;
            }

            _snapshots.Add(snapshot);
            if (_snapshots.Count > Capacity) _snapshots.RemoveAt(0);
        }

        public void Clear()
        {
            _snapshots.Clear();
            _hasPlayback = false;
        }

        public bool TrySample(float deltaTime, double delay, float snapDistance, out TransformSnapshot result)
        {
            result = default;
            if (_snapshots.Count == 0) return false;

            double target = _snapshots[_snapshots.Count - 1].Time - delay;
            if (!_hasPlayback || Math.Abs(target - _playbackTime) > ResyncThreshold)
            {
                _playbackTime = target;
                _hasPlayback = true;
            }
            else
            {
                // Follow the sender's clock, nudging toward the target to absorb jitter.
                _playbackTime += deltaTime;
                _playbackTime += (target - _playbackTime) * DriftCorrection;
            }

            while (_snapshots.Count > 2 && _snapshots[1].Time <= _playbackTime)
                _snapshots.RemoveAt(0);

            var first = _snapshots[0];
            var last = _snapshots[_snapshots.Count - 1];

            if (_snapshots.Count == 1 || _playbackTime <= first.Time)
            {
                result = first;
                return true;
            }

            if (_playbackTime >= last.Time)
            {
                result = last;
                return true;
            }

            var from = _snapshots[0];
            var to = _snapshots[1];

            if ((to.Position - from.Position).sqrMagnitude > snapDistance * snapDistance)
            {
                result = to;
                return true;
            }

            float t = (float)((_playbackTime - from.Time) / (to.Time - from.Time));
            result = TransformSnapshot.Lerp(from, to, t);
            return true;
        }
    }
}
