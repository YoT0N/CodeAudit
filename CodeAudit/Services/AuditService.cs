using System;
using System.Collections.Generic;
using CodeAudit.Models;

namespace CodeAudit.Services
{
    public static class AuditService
    {
        public static AuditResult Analyze(string code, string language)
        {
            var result = new AuditResult { Language = language };

            if (language == "Python")
            {
                result.Halstead = PythonAnalyzer.AnalyzeHalstead(code);
                result.McCabe = PythonAnalyzer.AnalyzeMcCabe(code);
                result.Chepin.Variables = PythonAnalyzer.ExtractVariables(code);
            }
            else if (language == "C#")
            {
                result.Halstead = CSharpAnalyzer.AnalyzeHalstead(code);
                result.McCabe = CSharpAnalyzer.AnalyzeMcCabe(code);
                result.Chepin.Variables = CSharpAnalyzer.ExtractVariables(code);
            }
            else if (language == "JavaScript")
            {
                // JS uses same logic as C# for now
                result.Halstead = CSharpAnalyzer.AnalyzeHalstead(code);
                result.McCabe = CSharpAnalyzer.AnalyzeMcCabe(code);
                result.Chepin.Variables = CSharpAnalyzer.ExtractVariables(code);
            }

            return result;
        }
    }
}
