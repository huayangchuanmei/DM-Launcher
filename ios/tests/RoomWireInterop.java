package com.dm.launcher;

import java.nio.charset.StandardCharsets;
import java.util.Base64;
import java.util.Arrays;
import java.util.UUID;

public final class RoomWireInterop {
    public static void main(String[] args) throws Exception {
        UUID session = UUID.fromString("00112233-4455-6677-8899-aabbccddeeff");
        switch (args[0]) {
            case "bytes":
                System.out.println(Base64.getEncoder().encodeToString(RoomWire.sessionBytes(session)));
                break;
            case "digest":
                System.out.println(RoomWire.digest(Arrays.asList(
                    String.join("", java.util.Collections.nCopies(64, "a")),
                    String.join("", java.util.Collections.nCopies(64, "B")))));
                break;
            case "fetch":
                System.out.println(Base64.getEncoder().encodeToString(RoomWire.fetch(Integer.parseInt(args[1]), session)));
                break;
            case "host":
            case "skin-host":
                try (RoomWire.Host host = new RoomWire.Host(session, "[]".getBytes(StandardCharsets.UTF_8))) {
                    if (args[0].equals("skin-host")) {
                        host.skinHandler = (input, output) -> {
                            int length = input.readInt();
                            if (length < 1 || length > 90000) throw new java.io.IOException("Invalid length");
                            byte[] entry = new byte[length];
                            input.readFully(entry);
                            byte[] roster = ("[" + new String(entry, StandardCharsets.UTF_8) + "]")
                                .getBytes(StandardCharsets.UTF_8);
                            output.writeInt(roster.length);
                            output.write(roster);
                            output.flush();
                        };
                    }
                    System.out.println(host.port());
                    System.out.flush();
                    host.serve();
                }
                break;
            default: throw new IllegalArgumentException();
        }
    }
}
