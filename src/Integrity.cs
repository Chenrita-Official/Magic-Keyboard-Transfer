using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;

internal static class Integrity
{
    const string Modulus = "wBqo2DhOKQ2+ogIH4s6C3xAYFiEHyBHfc3akZlkwwg3M+tX6yjfh+dh4TxqT83dRJ6UjU4aqKS85lU4mO2eGOZRmdOcC5sqYByrzqEtXRbnOtpwYUNFfb7vaNvWNbPaY7yVD+7TkgxmTTglSWiJO7QjWhnfcnngmvMGerDAi5MxyJVGrs+r+ha+nGd2mm1B6NAzHXRrPV9zIqDRrn9ZiEq6OOu6McwPPm1b8dBNNtTeFkRk70x9On1P2XPgGbkCnV7myNKXwWP78KzFR5JkN7id77klOgxodKW3plq34FJlmwW+mPjgLYNCV89n3aNcDvTYd2v33J8gmy0AtqVrF+5Xh/mLvAdPBnyAdUxIWo15TMR9LYnRCWRTh4RCLLSzSzJPdFx/2GYShj6NUovB5bMlkYdbZ66TfX/iP2UVRis2L2kUgByuvariNcS5t8X+jUJ1kIi7Ll7JD0HXm8SOYRPBdWTFZrIe+ksy+BS3GCrgTxAK1OASgFBALnvBrSExt";

    // Bind the role and versioned installer name to the digest.
    internal static void Verify(Stream input, string name, byte[] signature)
    {
        if (signature.Length != 384) throw new InvalidDataException("Invalid signature length");
        input.Position = 0;
        using (var sha = SHA256.Create())
        using (var rsa = new RSACng())
        {
            var hash = BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
            var message = Encoding.UTF8.GetBytes("MKT-v1\n" + name + "\n" + hash);
            rsa.ImportParameters(new RSAParameters {
                Modulus = Convert.FromBase64String(Modulus), Exponent = new byte[]{1,0,1}
            });
            if (!rsa.VerifyData(message, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                throw new InvalidDataException("Release signature mismatch");
        }
    }

    internal static void VerifyFile(string path)
    {
        var signature = new FileInfo(path + ".sig");
        if (signature.Length != 384) throw new InvalidDataException();
        using (var file = File.OpenRead(path))
            Verify(file, Path.GetFileName(path), File.ReadAllBytes(signature.FullName));
    }

    internal static void RestrictDirectory(string path)
    {
        var directory = new DirectoryInfo(path);
        if (directory.Parent == null || (directory.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Unsafe destination");
        var permissions = new DirectorySecurity();
        permissions.SetAccessRuleProtection(true, false);
        var ids = new[] { WindowsIdentity.GetCurrent().User,
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null) };
        foreach (var sid in ids)
            permissions.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None, AccessControlType.Allow));
        directory.SetAccessControl(permissions);
    }

    internal static void ProtectInstallation(string path)
    {
        var directory = new DirectoryInfo(path);
        if ((!directory.Name.Equals("Magic Keyboard Transfer", StringComparison.OrdinalIgnoreCase)
             && !directory.Name.Equals("Magic Tray Tool", StringComparison.OrdinalIgnoreCase))
            || directory.GetDirectories().Length != 0) throw new IOException("Dedicated folder required");
        foreach (var f in directory.GetFiles())
        {
            if ((f.Attributes & FileAttributes.ReparsePoint)!=0 ||
                !System.Text.RegularExpressions.Regex.IsMatch(f.Name,
                    @"^((Magic Tray Tool|Magic Keyboard Transfer)\.exe(\.sig)?|unins[0-9]+\.(exe|dat|msg|tmp))$",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                throw new IOException("Unexpected file in application folder");
        }
        RestrictDirectory(path);
    }
}

