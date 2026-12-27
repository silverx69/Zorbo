namespace Zorbo.Data
{
    public static class SimpleCiphers
    {
        public static byte[] D67(byte[] data, int b) {
            byte[] result = new byte[data.Length];
            for (int i = 0; i < data.Length; i++) {
                byte curr = data[i];
                result[i] = (byte)((curr ^ (b >> 8)) & 255);
                b = ((b + curr) * 23219 + 36126) & 65535;
            }
            return result;
        }

        public static byte[] E67(byte[] data, int b) {
            byte[] result = new byte[data.Length];
            for (int i = 0; i < data.Length; i++) {
                result[i] = (byte)((data[i] ^ (b >> 8)) & 255);
                b = ((result[i] + b) * 23219 + 36126) & 65535;
            }
            return result;
        }
    }
}