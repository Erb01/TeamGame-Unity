using UnityEngine;
namespace DeliveryDash
{
    // Cosmetics never modify movement, hitboxes or delivery difficulty.
    // The four couriers are animated characters from the free Quaternius pack (CC0),
    // stored in Assets/DeliveryDash/Resources/Couriers.
    public static class DDCharacters
    {
        public const int Count = 4;
        public static readonly string[] Names = { "AYA / City Sprint", "ARMAN / Alpine Express", "ZERE / Night Shift", "TIMUR / Business Express" };
        public static readonly string[] Models = { "Female_Casual", "Male_Casual", "Female_Alternative", "Male_Suit" };
        public static readonly string[] Descriptions = {
            "Casual city courier in a light jacket. Made for the streets of Almaly.",
            "Sporty courier in a hoodie, used to long runs at the foot of the Alatau.",
            "Night shift courier with a bright accent bag for the neon skyline.",
            "Courier in a suit for express deliveries to the offices of Esentai."
        };
        public static int Clamp(int index) { return Mathf.Clamp(index, 0, Count - 1); }
        public static string Model(int index) { return Models[Clamp(index)]; }
        public static Color Jacket(int index)
        {
            switch (Clamp(index))
            {
            case 1: return new Color(1f, .49f, .12f);
            case 2: return new Color(.48f, .28f, .84f);
            case 3: return new Color(.88f, .92f, .95f);
            default: return new Color(.12f, .75f, .68f);
            }
        }
        public static Color Accent(int index)
        { return index == 0 ? new Color(1, .66f, .19f) : index == 1 ? new Color(.55f, .9f, 1) :
                index == 2                                          ? new Color(1, .28f, .65f) :
                                                                      new Color(.2f, .96f, .88f); }
    }
}
