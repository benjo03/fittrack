namespace FitTrack.Api.Constants;

public static class ValidationMessages
{
    public const string Required = "Polje je obavezno.";
    public const string ReferenceNameRequired = "Naziv je obavezan.";
    public const string ReferenceNameLength = "Naziv može imati najviše 100 znakova.";
    public const string SearchLength = "Pretraga može imati najviše 100 znakova.";
    public const string Username = "Korisničko ime mora imati 3-50 znakova: slova, brojevi, tačka, crtica ili donja crta.";
    public const string Email = "Unesite e-mail u formatu ime@domena.com.";
    public const string Phone = "Telefon mora imati 6-15 cifara, npr. +38761123456.";
    public const string Password = "Lozinka mora imati 8-100 znakova, najmanje jedno slovo i jednu cifru.";
    public const string UsernameTooLong = "Korisničko ime može imati najviše 50 znakova.";
    public const string PasswordTooLong = "Lozinka može imati najviše 100 znakova.";
    public const string PasswordsDoNotMatch = "Lozinke se ne podudaraju.";
    public const string PersonName = "Najviše 100 znakova.";
    public const string Bio = "Najviše 1000 znakova.";
    public const string ReasonRequired = "Razlog odbijanja je obavezan.";
    public const string ReasonLength = "Razlog može imati najviše 1000 znakova.";
    public const string BirthDate = "Korisnik mora imati između 13 i 120 godina.";
    public const string Height = "Visina mora biti između 50 i 260 cm.";
    public const string UsernameTaken = "Korisničko ime je zauzeto.";
    public const string EmailTaken = "E-mail je već registrovan.";
    public const string WrongCredentials = "Pogrešno korisničko ime ili lozinka.";
    public const string AccountDeactivated = "Korisnički račun je deaktiviran.";
    public const string ResetCodeRequested = "Ako nalog s tim e-mailom postoji, poslali smo kod za promjenu lozinke.";
    public const string ResetCodeFormat = "Kod mora imati 6 cifara.";
    public const string InvalidResetCode = "Kod nije ispravan ili je istekao.";
    public const string WrongCurrentPassword = "Trenutna lozinka nije ispravna.";
    public const string InvalidValue = "Neispravna vrijednost.";
    public const string NoProfileImage = "Nemate profilnu sliku.";
    public const string InvalidRequestBody = "Sadržaj zahtjeva nedostaje ili nije ispravan.";
}
