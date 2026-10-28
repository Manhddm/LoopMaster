using System;
using System.Collections.Generic;
using LoopMaster.Development.Scripts.Input;
using R3;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using VContainer.Unity;

namespace LoopMaster.Scripts.Input
{
    public class InputController : ITouch, ITickable, IDisposable
    {
        public bool IsActive { get; set; } = true;
        public ReactiveCommand<Vector2> OnTouch { get; } = new ReactiveCommand<Vector2>();
        private Pointer _activePointer;
        private readonly List<RaycastResult> _raycastResults = new(16);
        private PointerEventData _eventData;
        private EventSystem _eventSystem;
        public void Tick()
        {
            if (!IsActive) return;
            HandleInput();
        }
         private void HandleInput()
        {
            _activePointer = ResolveNewPointer();
            if (_activePointer == null || PointerOverUI(_activePointer)) return;
            OnTouch.Execute(_activePointer.position.ReadValue());
        }

        private Pointer ResolveNewPointer()
        {
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
                return Touchscreen.current;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                return Mouse.current;
            return null;
        }

        public bool PointerOverUI(Pointer pointer)
        {
            if (EventSystem.current == null || pointer == null)
                return false;

            if (_eventSystem != EventSystem.current)
            {
                _eventSystem = EventSystem.current;
                _eventData = new PointerEventData(_eventSystem);
            }
            _eventData.Reset();
            _eventData.position = pointer.position.ReadValue();
            _raycastResults.Clear();
            EventSystem.current.RaycastAll(_eventData, _raycastResults);
            for (int i = 0; i < _raycastResults.Count; i++)
                if (_raycastResults[i].module is UnityEngine.UI.GraphicRaycaster) return true;
            return false;
        }

        public void Dispose()
        {
            OnTouch.Dispose();
        }
    }
}
