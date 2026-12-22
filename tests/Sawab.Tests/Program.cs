using System;
using Sawab;

int failures = 0;

void Check(string input, Direction expectedDir, string expected)
{
    string actual = LayoutConverter.AutoConvert(input, out Direction dir);
    bool ok = dir == expectedDir && actual == expected;
    if (!ok) failures++;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  \"{input}\" → \"{actual}\" ({dir})" + (ok ? "" : $"  expected \"{expected}\" ({expectedDir})"));
}

Check("hgsghl ugd;l", Direction.ToArabic, "السلام عليكم");
Check("lvpfh", Direction.ToArabic, "مرحبا");
Check("lh`h jrw]", Direction.ToArabic, "ماذا تقصد");
Check("Hkh", Direction.ToArabic, "أنا");
Check("igh", Direction.ToArabic, "هلا");
Check("hgsghl ugd;l, ;dt hgphg?", Direction.ToArabic, "السلام عليكمو كيف الحال؟");
Check("اثممخ", Direction.ToEnglish, "hello");
Check("اثممخ صخقمي", Direction.ToEnglish, "hello world");
Check("السلام hgsghl", Direction.ToArabic, "السلام السلام");
Check("12345", Direction.None, "12345");
Check("", Direction.None, "");

Console.WriteLine(failures == 0 ? "\nAll tests passed." : $"\n{failures} test(s) failed.");
return failures == 0 ? 0 : 1;
