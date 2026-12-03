using UnityEngine;

namespace ForgeLightToolkit.Runtime {
    public class ForgeLightSkeleton : MonoBehaviour {
        // Ordered array of the bones of the skeleton. [0] is always the object this component exists on
        public Transform[] bones;
    }
}
