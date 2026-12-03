using Unity.Mathematics;
using UnityEngine;

namespace ForgeLightToolkit.Editor {
    public static class AxisConversion {
        public static Vector4 Position(Vector4 pos) {
            // acount for zaxis inversion
            pos.z = -pos.z;
            return pos;
        }

        public static Vector3 Position(Vector3 pos) {
            // acount for zaxis inversion
            pos.z = -pos.z;
            return pos;
        }

        public static Quaternion Rotation(Vector4 eulerRot) {
            // Looks like they stored it as heading pitch roll in radians, but unity eulers are pitch, heading, roll in deg
            // to account for the zaxis inversion, invert the rotation on the x and y axis (heading and pitch)
            return Quaternion.Euler(-eulerRot.y * Mathf.Rad2Deg, -eulerRot.x * Mathf.Rad2Deg, eulerRot.z * Mathf.Rad2Deg);
        }

        public static (Vector3 pos, Quaternion rot, Vector3 scale) Components(Matrix4x4 matrix, float f = -1) {
            // negate the x position, seems to be an engine difference (but oddly, we dont need to negate anything else...???)
            // That comment seems wrong... TODO
            var position = matrix.GetPosition();
            //position.x = -position.x;
            position.z = -position.z;
            // handle difference between ForgeLight (YXZ / HPR) and Unity (ZXY / RPH) by abusing the com.unity.mathematics package
            var rotEulerDeg = (Vector3) math.degrees(math.EulerYXZ(matrix.rotation));
            // we also need to negate the x here for some reason...
            rotEulerDeg.x = -rotEulerDeg.x;
            var rotation = Quaternion.Euler(rotEulerDeg);
            var scale = matrix.lossyScale;

            return (position, rotation, scale);
        }
    }
}
