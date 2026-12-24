package com.dm.launcher;

import java.io.DataInputStream;
import java.io.DataOutputStream;
import java.io.IOException;

// The wire test exercises manifest framing only.
final class RoomModSync {
    static void serve(java.io.File root, byte[] payload, DataInputStream in, DataOutputStream out) throws IOException {
        throw new IOException("Transfer is outside this test");
    }
}
