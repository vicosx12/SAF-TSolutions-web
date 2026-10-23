Acest ZIP este overlay pentru proiectul local SAFTValidator-web deja reparat de utilizator.
1. Extrage ZIP intr-un folder temporar.
2. Din folderul proiectului ruleaza: powershell -ExecutionPolicy Bypass -File <folder-overlay>\apply-to-current.ps1 -ProjectRoot .
3. dotnet restore .\SAFTValidator.slnx
4. dotnet build .\SAFTValidator.slnx -c Release --no-restore
Nu suprascrie ValidatorDbContext.cs sau testele Firebird locale reparate.
