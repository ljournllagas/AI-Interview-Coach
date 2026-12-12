using System.Security.Cryptography;
using System.Text;

namespace InterviewCoach.Infrastructure.Documents;

public static class TextHash
{
    public static string Compute(string text) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
