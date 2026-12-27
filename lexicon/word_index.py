"""Shared on-disk format for the dictionary and optional pronunciations."""
import struct
from itertools import accumulate


def pack(kind, entries):
    body = bytearray()
    lengths = []
    previous = b""
    for word, value in entries:
        key = word.encode("ascii")
        if key <= previous or b"\0" in key or key.startswith(b" "):
            raise ValueError(f"Invalid or unsorted key: {word!r}")
        previous = key
        record = key + b"\0" + value.encode("utf8")
        lengths.append(len(record))
        body.extend(record)
    count = len(lengths)
    if not 1 <= count <= 1_000_000:
        raise ValueError("Invalid word count")
    if max(lengths) <= 255:
        return struct.pack("<4sI", kind+b"2", count) + bytes(lengths) + body
    # Preserve long entries without imposing a new limit on future dictionaries.
    offsets = accumulate(lengths, initial=0)
    return struct.pack(f"<4sI{count+1}I", kind+b"1", count, *offsets) + body


def records(raw, kind):
    magic, count = struct.unpack_from("<4sI", raw)
    if not 1 <= count <= 1_000_000:
        raise ValueError("Invalid word count")
    if magic == kind+b"2":
        start = 8+count
        offsets = accumulate(raw[8:start], initial=start)
    elif magic == kind+b"1":
        start = 12+4*count
        offsets = (start+i for i in struct.unpack_from(f"<{count+1}I", raw, 8))
    else:
        raise ValueError("Unknown word index")
    position = next(offsets)
    if position != start or start+2*count > len(raw):
        raise ValueError("Invalid word index size")
    for end in offsets:
        if end <= position or end > len(raw):
            raise ValueError("Invalid word position")
        key, separator, value = raw[position:end].partition(b"\0")
        if not key or key.startswith(b" ") or not separator:
            raise ValueError("Invalid word record")
        yield key, value
        position = end
    if position != len(raw):
        raise ValueError("Word index size mismatch")
