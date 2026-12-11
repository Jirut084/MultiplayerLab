using System;
using UnityEngine;

namespace DG333.Networking
{
    public enum NetworkConnectionState
    {
        Offline,
        Connecting,
        ConnectedToMaster,
        InLobby,
        JoiningRoom,
        InRoom
    }

    /// <summary>
    /// คำสั่งเชื่อมต่อจาก UI (Host / Join / Server Only / Disconnect)
    /// </summary>
    public interface IConnectionControl
    {
        NetworkConnectionState CurrentState { get; }
        event Action<NetworkConnectionState> StateChanged;

        void Host();
        void Join(string address);
        void StartServerOnly();
        void Disconnect();
    }

    /// <summary>
    /// สัญญามาตรฐาน (Agnostic Provider Contract) สำหรับระบบ Network
    /// ช่วยให้ UI และ Game Loop ไม่ผูกติดกับ Photon, Mirror, หรือ Netcode โดยตรง
    /// </summary>
    public abstract class Base_NetworkProvider : MonoBehaviour
    {
        public NetworkConnectionState CurrentState { get; protected set; } = NetworkConnectionState.Offline;
        public Action<NetworkConnectionState> OnStateChanged;
        public event Action OnReadyToSpawn;

        public abstract void Connect();
        public abstract void Disconnect();
        public abstract void CreateRoom();
        public abstract void JoinLobby();
        public abstract void JoinRandomRoom();
        public abstract string CurrentRoomName { get; }
        public abstract void SpawnGameplayObjects();

        protected virtual void UpdateState(NetworkConnectionState newState)
        {
            CurrentState = newState;
            OnStateChanged?.Invoke(newState);
            Debug.Log($"<color=cyan>[NetworkProvider] State Changed: {newState}</color>");
        }

        protected void NotifyReadyToSpawn() => OnReadyToSpawn?.Invoke();
    }

    /// <summary>
    /// หา implementation ของ interface จาก Component ที่ผูกไว้ใน Inspector (DI ผ่าน Inspector)
    /// ถ้าไม่ได้ผูก จะค้นหาใน Scene หนึ่งครั้งเป็นทางสำรอง
    /// </summary>
    public static class SceneInterface
    {
        public static T Resolve<T>(MonoBehaviour assigned) where T : class
        {
            if (assigned != null && assigned is T direct) return direct;   // != null ของ Unity: ข้าม Component ที่ถูกทำลายแล้ว

            foreach (var behaviour in UnityEngine.Object.FindObjectsByType<MonoBehaviour>())
            {
                if (behaviour is T found) return found;
            }
            return null;
        }
    }
}
