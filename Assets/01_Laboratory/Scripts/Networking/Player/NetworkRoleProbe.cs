using UnityEngine;
using Mirror;

namespace DG333.Networking
{
    public class NetworkRoleProbe : NetworkBehaviour
    {
        public override void OnStartClient()
        {
            Debug.Log($"[RoleProbe] {name}: isServer={isServer} isClient={isClient} isLocalPlayer={isLocalPlayer} isOwned={isOwned}");
        }
    }
}
