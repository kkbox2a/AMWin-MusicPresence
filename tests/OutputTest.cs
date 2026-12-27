using System;
using Handheld;

class OutputTest {
    static int Main() {
        string[] expected = { "REMOTE_OUTPUT", null, "UNVERIFIED_OUTPUT", null,
            "UNVERIFIED_OUTPUT", null, "UNVERIFIED_OUTPUT", "UNVERIFIED_OUTPUT",
            "UNVERIFIED_OUTPUT", "UNVERIFIED_OUTPUT", "UNVERIFIED_OUTPUT" };
        for (uint i = 0; i < expected.Length; i++) {
            if (Monitor.FormStatus(19, i) != expected[i]) return 1;
            if (Monitor.FormStatus(0, i) != "UNVERIFIED_OUTPUT") return 2;
        }
        if (Monitor.FormStatus(19, uint.MaxValue) != "UNVERIFIED_OUTPUT") return 3;
        Console.WriteLine("23 output classification checks passed.");
        return 0;
    }
}
