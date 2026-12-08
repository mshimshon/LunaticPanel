using LunaticPanel.Package.Server.Domain.Validators;
using System.Text.RegularExpressions;

namespace LunaticPanel.Package.Server.Tests;

public class ValidatorTests
{
    [Theory]
    [InlineData("plugin.dll")]
    [InlineData("MyPlugin.dll")]
    [InlineData("core.module.dll")]
    [InlineData("ABC123.dll")]
    public void PkgEntryFile_ShouldValidate(string file)
    {
        bool valid = Regex.IsMatch(file, DomainValidationExt.PKG_ENTRYFILE_VALIDATION_PATTERN);
        Assert.True(valid);
    }

    [Theory]
    [InlineData("plugin")]            // missing .dll
    [InlineData("plugin.exe")]        // wrong extension
    [InlineData("plug/in.dll")]       // slash
    [InlineData("plug\\in.dll")]      // backslash
    [InlineData("plug:in.dll")]       // colon
    [InlineData("plug*in.dll")]       // asterisk
    [InlineData("plug?in.dll")]       // question mark
    [InlineData("plug\"in.dll")]      // quote
    [InlineData("plug<in.dll")]       // <
    [InlineData("plug>in.dll")]       // >
    [InlineData("plug|in.dll")]       // |
    [InlineData(".dll")]              // empty name before extension
    public void PkgEntryFile_ShouldNOTValidate(string file)
    {
        bool valid = Regex.IsMatch(file, DomainValidationExt.PKG_ENTRYFILE_VALIDATION_PATTERN);
        Assert.False(valid);
    }

    [Theory]
    [InlineData("Alpha")]
    [InlineData("Alpha.Beta")]
    [InlineData("Core.System.Module")]
    [InlineData("A.B.C")]
    public void PkgId_ShouldValidate(string value)
    {
        bool valid = Regex.IsMatch(value, DomainValidationExt.PKG_ID_VALIDATION_PATTERN);
        Assert.True(valid);
    }

    [Theory]
    [InlineData("alpha1")]
    [InlineData("alpha.beta1")]
    [InlineData("alpha_beta")]
    [InlineData("alpha-beta")]
    [InlineData("alpha..beta")]
    [InlineData(".alpha")]
    [InlineData("alpha.")]
    [InlineData("alpha beta")]
    public void PkgId_ShouldNOTValidate(string value)
    {
        bool valid = Regex.IsMatch(value, DomainValidationExt.PKG_ID_VALIDATION_PATTERN);
        Assert.False(valid);
    }

    [Theory]
    [InlineData("Hello")]
    [InlineData("123")]
    [InlineData("!@#$")]
    [InlineData("\t")]      // tab is allowed
    [InlineData("\n")]      // newline is allowed
    [InlineData("\r")]      // carriage return is allowed
    [InlineData("\x00")]    // null byte is allowed
    public void AsciiStrict_ShouldValidate(string value)
    {
        bool valid = Regex.IsMatch(value, DomainValidationExt.ASCI_STRICT_VALIDATION_PATTERN);
        Assert.True(valid);
    }

    [Theory]
    [InlineData("ă")]       // non‑ASCII
    [InlineData("€")]       // non‑ASCII
    [InlineData("🙂")]      // emoji
    [InlineData("𐍈")]      // outside BMP
    public void AsciiStrict_ShouldNOTValidate(string value)
    {
        bool valid = Regex.IsMatch(value, DomainValidationExt.ASCI_STRICT_VALIDATION_PATTERN);
        Assert.False(valid);
    }
    [Theory]
    [InlineData("Hello")]
    [InlineData("Hello World")]
    [InlineData("123456")]
    [InlineData("!@#$%^&*()")]
    [InlineData("[]{}<>?/\\|")]
    [InlineData("~`")]
    public void AsciiPrintable_ShouldValidate(string value)
    {
        bool valid = Regex.IsMatch(value, DomainValidationExt.ASCI_PRINTABLE_VALIDATION_PATTERN);
        Assert.True(valid);
    }

    [Theory]
    [InlineData("\t")]          // tab
    [InlineData("\n")]          // newline
    [InlineData("\r")]          // carriage return
    [InlineData("ă")]           // non‑ASCII
    [InlineData("€")]           // non‑ASCII
    [InlineData("🙂")]          // emoji
    public void AsciiPrintable_ShouldNOTValidate(string value)
    {
        bool valid = Regex.IsMatch(value, DomainValidationExt.ASCI_PRINTABLE_VALIDATION_PATTERN);
        Assert.False(valid);
    }

    [Theory]
    [InlineData("ABC")]
    [InlineData("abc")]
    [InlineData("A1B2C3")]
    [InlineData("string")]
    [InlineData("123")]
    public void Alphanum_ShouldValidate(string value)
    {
        bool valid = Regex.IsMatch(value, DomainValidationExt.ALPHANUM_VALIDATION_PATTERN);
        Assert.True(valid);
    }

    [Theory]
    [InlineData("abc def")]
    [InlineData("a.b")]
    [InlineData("a-b")]
    [InlineData("a_b")]
    [InlineData("a!")]
    public void Alphanum_ShouldNOTValidate(string value)
    {
        bool valid = Regex.IsMatch(value, DomainValidationExt.ALPHANUM_VALIDATION_PATTERN);
        Assert.False(valid);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("abc def")]
    [InlineData("A B C")]
    [InlineData("file.name")]
    [InlineData("Version 1.0")]
    [InlineData("Hello World 2.0")]
    public void AlphanumSpaceDot_ShouldValidate(string value)
    {
        bool valid = Regex.IsMatch(value, DomainValidationExt.ALPHANUM_SCPPUNCT_VALIDATION_PATTERN, RegexOptions.IgnoreCase);
        Assert.True(valid);
    }

    [Theory]
    [InlineData("abc-def")]   // hyphen
    [InlineData("a_b")]       // underscore
    [InlineData("a!")]        // punctuation
    [InlineData("a?")]
    [InlineData("a:")]
    [InlineData("a/")]
    [InlineData("a\\")]
    [InlineData("a@")]
    [InlineData("a#")]
    public void AlphanumSpaceDot_ShouldNOTValidate(string value)
    {
        bool valid = Regex.IsMatch(value, DomainValidationExt.ALPHANUM_SCPPUNCT_VALIDATION_PATTERN, RegexOptions.IgnoreCase);
        Assert.False(valid);
    }




}
