using UnityEngine;

namespace Crosse
{
    /// <summary>
    /// How a bot in his stance gets to his spot. He settles on his feet and lets his man drift a little before he slides after
    /// him, then slides all the way: he does not start and stop with every small move. His spot is worked out a few times a
    /// second, so it comes in hops; he follows it smoothly.
    /// </summary>
    public struct SettledSteps
    {
        const float GoAt = 0.45f, StopAt = 0.12f;   // m from his spot where he sets off, and where he is there
        const float FullAt = 2f, Least = 0.18f;     // m from it where he goes flat out, and the least share of his pace while he moves
        const float Ease = 0.10f;                   // s his idea of the spot takes to follow a new one
        const float NewSpot = 4f;                   // m: farther off than this it is another spot altogether

        Vector3 spot;
        bool known, going;

        /// <param name="eased">False when the spot already moves smoothly.</param>
        public Vector3 Toward(Vector3 from, Vector3 to, bool eased, float dt)
        {
            if (!eased || !known || (to - spot).magnitude > NewSpot) spot = to;
            else spot = Vector3.Lerp(spot, to, 1f - Mathf.Exp(-dt / Ease));
            known = true;
            Vector3 d = spot - from;
            d.y = 0f;
            float m = d.magnitude;
            going = m > (going ? StopAt : GoAt);
            return going ? d / m * Mathf.Clamp(m / FullAt, Least, 1f) : Vector3.zero;
        }

        /// <summary>He is doing something else: start afresh next time.</summary>
        public void Forget() { known = going = false; }
    }
}
