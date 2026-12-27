"""Public apksigner output fixtures only. No keys, APK or Android SDK required."""
from unittest import TestCase

from verify_apk import verify_signer


PIN = "931f99c8e7b1f8218f27d9990286588479c8f3f9b8a8acc35fd3d5e17a46b989"
OLD = "Signer #1"
NEW = "V3.0 Signer:"


def digest(prefix, value=PIN):
    return f"{prefix} certificate SHA-256 digest: {value}"


def output(prefix):
    return "\n".join([
        f"{prefix} certificate DN: CN=MyDefense Staging, O=MyDefense",
        digest(prefix),
        f"{prefix} certificate SHA-1 digest: {'a' * 40}",
        f"{prefix} certificate MD5 digest: {'b' * 32}",
    ]) + "\n"


class Signing(TestCase):
    def test_build_tools_36(self):
        verify_signer(output(OLD).replace("\n", "\r\n"))
        verify_signer(digest(OLD))

    def test_build_tools_37(self):
        verify_signer(output(NEW))
        verify_signer(digest(NEW))

    def test_missing_or_wrong_certificate(self):
        for text in ("", "\n", digest(OLD, ""), digest(NEW, PIN[:-1]),
                     digest(OLD, "0" * 64), digest(NEW, PIN + " extra"),
                     f"{NEW} certificate DN: {PIN}", f"{OLD} public key SHA-256 digest: {PIN}"):
            with self.subTest(text=text), self.assertRaises(ValueError):
                verify_signer(text)

    def test_unknown_or_ambiguous_signer(self):
        for text in (digest("Signer #2"), digest("V3.1 Signer:"), digest("Unknown"),
                     output(OLD) + output(NEW), output(NEW) + digest(NEW),
                     output(OLD) + digest("Signer #2", "0" * 64),
                     output(NEW) + digest("Source Stamp Signer"),
                     output(NEW) + digest("Unknown"),
                     output(OLD) + f"{NEW} certificate DN: Other",
                     output(NEW) + f"{NEW} certificate DN: Duplicate",
                     output(OLD) + "Unexpected output",
                     digest(NEW) + " " + digest(NEW)):
            with self.subTest(text=text), self.assertRaises(ValueError):
                verify_signer(text)
