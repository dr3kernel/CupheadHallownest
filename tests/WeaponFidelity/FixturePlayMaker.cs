using System;
using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;
using UnityEngine;

public sealed class PlayMakerFSM : MonoBehaviour
{
    public string FsmName;
    public readonly Fsm Fsm = new Fsm();
    public readonly FsmVariables FsmVariables = new FsmVariables();
    public readonly List<string> Events = new List<string>();
    internal Action<string> OnEvent { get; set; }
    public void SendEvent(string name)
    {
        Events.Add(name);
        OnEvent?.Invoke(name);
    }

    public static PlayMakerFSM FindFsmOnGameObject(GameObject gameObject, string name) =>
        gameObject.Components.OfType<PlayMakerFSM>().FirstOrDefault(fsm => fsm.FsmName == name);
}

namespace HutongGames.PlayMaker
{
    public sealed class Fsm
    {
        public FsmState ActiveState;
        internal Action<FsmEvent, FsmEventData> OnProcessEvent;
        public void ProcessEvent(FsmEvent evt, FsmEventData sender) => OnProcessEvent?.Invoke(evt, sender);
    }
    public sealed class FsmState
    {
        public ActionState[] Actions = Array.Empty<ActionState>();
        public FsmTransition[] Transitions = Array.Empty<FsmTransition>();
    }
    public sealed class FsmTransition
    {
        public string EventName;
        public FsmEvent FsmEvent => new FsmEvent { Name = EventName };
    }
    public sealed class FsmEvent { public string Name; }
    public sealed class FsmEventData { public Fsm SentByFsm; public GameObject SentByGameObject; }
    public abstract class ActionState { public bool Enabled = true; }
    public sealed class FsmVariables
    {
        public FsmFloat[] FloatVariables = Array.Empty<FsmFloat>();
        public FsmInt[] IntVariables = Array.Empty<FsmInt>();
        public FsmBool[] BoolVariables = Array.Empty<FsmBool>();
        public FsmFloat FindFsmFloat(string name) => FloatVariables.FirstOrDefault(v => v.Name == name);
        public FsmInt FindFsmInt(string name) => IntVariables.FirstOrDefault(v => v.Name == name);
        public FsmBool FindFsmBool(string name) => BoolVariables.FirstOrDefault(v => v.Name == name);
        public FsmBool GetFsmBool(string name) => FindFsmBool(name) ?? new FsmBool(name);
    }
    public sealed class FsmFloat
    {
        public readonly string Name;
        public float Value;
        public FsmFloat(string name) { Name = name; }
    }
    public sealed class FsmInt
    {
        public readonly string Name;
        public int Value;
        public FsmInt(string name) { Name = name; }
    }
    public sealed class FsmBool
    {
        public readonly string Name;
        public bool Value;
        public FsmBool(string name) { Name = name; }
    }
    public sealed class FsmString { public string Value; public bool IsNone; }
}

namespace HutongGames.PlayMaker.Actions
{
    public sealed class ReceivedDamage : ActionState
    {
        public FsmString fsmName, collideTag;
        public object sendEvent;
        internal Action<Collider2D> OnContact { get; set; }
        public void DoTriggerEnter2D(Collider2D collider) => OnContact?.Invoke(collider);
    }

    public sealed class Trigger2dEvent : ActionState
    {
        public FsmString collideTag;
        public object sendEvent;
        internal Action<Collider2D> OnContact { get; set; }
        public void DoTriggerEnter2D(Collider2D collider) => OnContact?.Invoke(collider);
    }
}
