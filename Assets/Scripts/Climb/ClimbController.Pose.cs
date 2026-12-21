using System.Collections.Generic;
using UnityEngine;

public partial class ClimbController
{
    [Header("Движение персонажа")]
    [Range(0, 2)] public float breathingStrength = 1f;
    [Range(0, 2)] public float strainStrength = 1f;
    [Range(0, 2)] public float checkpointStrength = 1f;
    public const float VictorySeconds = .94f;

    Transform chest, head;
    Quaternion chestRest, headRest;
    float idleWeight, tension, checkpointStart = float.NegativeInfinity;
    float victoryStart = float.NegativeInfinity;
    float kneeLift, kick, weightShift;
    bool celebrating;

    void OnEnable()
    {
        CheckpointFlag.Activated += SaluteFlag;
        GameManager.OnGameStateChanged += OnPoseState;
    }

    void OnDisable()
    {
        CheckpointFlag.Activated -= SaluteFlag;
        GameManager.OnGameStateChanged -= OnPoseState;
    }

    void BindPoseBones(Dictionary<string, Transform> map)
    {
        if (map.TryGetValue("mixamorig:Spine1", out chest)) chestRest = chest.localRotation;
        if (map.TryGetValue("mixamorig:Head", out head)) headRest = head.localRotation;
    }

    void SaluteFlag()
    {
        if (!broken && !celebrating) checkpointStart = Time.time;
    }

    void OnPoseState(GameState next)
    {
        if (next != GameState.Win || broken || !bodyRb || !visualRig || celebrating || !enabled) return;
        // Hold the final grip even if a timed platform disappears during the reward sequence.
        celebrating = true;
        victoryStart = Time.time;
        checkpointStart = float.NegativeInfinity;
        draggingPad = -1;
        breakTimer = 0;
        bodyRb.isKinematic = true;
        foreach (var pad in padRb) pad.isKinematic = true;
    }

    static float Beat(float time, float start, float peak, float end)
    {
        if (time <= start || time >= end) return 0;
        return time < peak ? Mathf.SmoothStep(0, 1, (time-start)/(peak-start))
                           : Mathf.SmoothStep(1, 0, (time-peak)/(end-peak));
    }

    // Work in the facing frame. The hands are solved against their original targets afterwards.
    void PoseTorso()
    {
        float now = Time.time;
        float win = now - victoryStart;
        float flag = now - checkpointStart;
        bool resting = !celebrating && draggingPad < 0 && state[0] == PadState.Gripped &&
                       state[1] == PadState.Gripped && bodyRb.linearVelocity.sqrMagnitude < .16f;
        idleWeight = Mathf.MoveTowards(idleWeight, resting ? 1 : 0, Time.deltaTime * (resting ? 2 : 6));
        float idle = idleWeight * breathingStrength;
        float breath = idle * Mathf.Sin(now * 2.25f);
        weightShift = idle * Mathf.Sin(now * 1.28f);
        float glance = idle * (Beat(now % 8, 1, 1.6f, 2.7f) - Beat(now % 8, 5, 5.6f, 6.6f));

        float load = breakEnabled && breakTimer > 0 ? Mathf.Clamp01(breakTimer / Mathf.Max(.01f, breakHoldTime)) : 0;
        tension = Mathf.MoveTowards(tension, load, Time.deltaTime * 7);
        float effort = strainStrength * tension;
        float tremor = effort * Mathf.Sin(now * 48);

        float nod = checkpointStrength * Beat(flag, .04f, .22f, .52f);
        float bounce = checkpointStrength * Beat(flag, 0, .17f, .61f);
        float prepare = Beat(win, 0, .14f, .31f);
        float pull = Beat(win, .12f, .39f, .92f);
        float cheer = Beat(win, .2f, .51f, 1.06f);
        float lift = .022f*breath + .12f*bounce - .048f*prepare + .31f*pull + .055f*effort;
        visualRig.position += visualRig.rotation * new Vector3(.026f*weightShift + .012f*tremor - .08f*pull, lift, 0);
        RotateFromRest(chest, chestRest, new Vector3(-2*breath + 6*effort + 7*prepare - 9*pull,
            3*weightShift + 9*cheer, -2*weightShift + 1.7f*tremor + 4*bounce + 8*pull));
        RotateFromRest(head, headRest, new Vector3(-3*breath - 7*glance*glance - 10*effort + 14*nod - 15*cheer,
            18*glance - 13*cheer, 3*weightShift - 6*nod - 6*pull));
        kneeLift = Beat(win, .15f, .43f, .96f) + .36f*bounce + .18f*effort;
        kick = Beat(win, .23f, .52f, 1.04f) + .32f*nod;
    }

    void RotateFromRest(Transform bone, Quaternion rest, Vector3 angles)
    {
        if (!bone) return;
        Quaternion frame = Quaternion.Inverse(bone.parent.rotation) * visualRig.rotation;
        bone.localRotation = frame * Quaternion.Euler(angles) * Quaternion.Inverse(frame) * rest;
    }

    // LegSwing writes fresh local rotations each frame before these offsets.
    void PoseLegs()
    {
        if (!_legSwing || !_legSwing.leftUpLeg || !_legSwing.rightUpLeg) return;
        var axis = visualRig.right;
        var front = visualRig.forward;
        _legSwing.rightUpLeg.rotation = Quaternion.AngleAxis(27*kneeLift + 3*weightShift, front)
            * Quaternion.AngleAxis(-42*kneeLift, axis) * _legSwing.rightUpLeg.rotation;
        if (_legSwing.rightLeg) _legSwing.rightLeg.rotation = Quaternion.AngleAxis(-34*kick, front)
            * Quaternion.AngleAxis(68*kneeLift + 9*kick, axis) * _legSwing.rightLeg.rotation;
        _legSwing.leftUpLeg.rotation = Quaternion.AngleAxis(-13*kick - 2*weightShift, front)
            * _legSwing.leftUpLeg.rotation;
        if (_legSwing.leftLeg) _legSwing.leftLeg.rotation = Quaternion.AngleAxis(28*kick + 4*Mathf.Abs(weightShift), axis)
            * _legSwing.leftLeg.rotation;
    }
}
