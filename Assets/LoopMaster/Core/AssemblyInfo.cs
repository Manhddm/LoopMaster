#if UNITY_EDITOR
// Editor regression fixtures can arrange internal gameplay state without exposing it to players.
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]
#endif
