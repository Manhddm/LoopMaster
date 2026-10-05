using System;
using System.Collections.Generic;
using R3;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using VContainer.Unity;

namespace LoopMaster.Scripts.Input
{
    public class InputController : ITouch, ITickable, IDisposable
    {
        public bool IsActive { get; set; }
        public ReactiveCommand<Vector3> OnTouch { get; } = new ReactiveCommand<Vector3>();
        private Pointer _activePointer;
        private List<RaycastResult> _raycastResults = new();
        public void Tick()
        {
            if (!IsActive) return;
            HandleInput();
        }
         private void HandleInput()
        {
            if (_activePointer == null)
            {
                _activePointer = ResolveNewPointer();
                if (_activePointer == null) return;

                if (PointerOverUI(_activePointer))
                {
                    _activePointer = null;
                    return;
                }
                
                OnTouch.Execute(_activePointer.position.ReadValue());
                return;
            }
            
            if (!_activePointer.added)
            {
                _activePointer = null;
            }
            
        }

        private Pointer ResolveNewPointer()
        {
            if (Touchscreen.current != null && Touchscreen.current.press.wasPressedThisFrame)
                return Touchscreen.current;
            if (Mouse.current != null && Mouse.current.press.wasPressedThisFrame)
                return Mouse.current;
            return null;
        }

        public bool PointerOverUI(Pointer pointer)
        {
            if (EventSystem.current == null || pointer == null)
                return false;

            var eventData = new PointerEventData(EventSystem.current)
            {
                position = pointer.position.ReadValue()
            };
            _raycastResults.Clear();
            EventSystem.current.RaycastAll(eventData, _raycastResults);
            return _raycastResults.Count > 0;
        }

        public void Dispose()
        {
            OnTouch.Dispose();
        }
    }
}