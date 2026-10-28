using System;
using Stateless;

namespace LoopMaster.Development.Scripts.FMS
{
    public abstract class State<TState, TCommand, TShared>
        where TState : Enum
        where TCommand : Enum
        where TShared : class
    {
        protected readonly StateMachine<TState, TCommand> StateMachine;
        protected readonly TShared Context;

        protected State(StateMachine<TState, TCommand> stateMachine, TShared context)
        {
            StateMachine = stateMachine;
            Context = context;
        }
    }
}