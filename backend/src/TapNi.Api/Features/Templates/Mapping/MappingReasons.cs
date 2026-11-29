namespace TapNi.Api.Features.Templates;

/// <summary>
/// Razlozi odbijanja potvrde mapiranja (<c>errors[].reason</c> uz <c>422 invalid_mapping</c>, contracts/staff-api.md)
/// sa porukom za radnika. Poruke ne sadrže ništa osim opisa pravila.
/// </summary>
public static class MappingReasons
{
    public const string InvalidField = "invalid_field";
    public const string DuplicateId = "duplicate_id";
    public const string LabelMissing = "label_missing";
    public const string InvalidSource = "invalid_source";
    public const string UnsupportedType = "unsupported_type";
    public const string InvalidAuto = "invalid_auto";
    public const string UnknownProfileKey = "unknown_profile_key";
    public const string TypeMismatch = "type_mismatch";
    public const string ProfileKeyNotAllowed = "profile_key_not_allowed";
    public const string FieldSlugMissing = "field_slug_missing";
    public const string DuplicateFieldSlug = "duplicate_field_slug";
    public const string RequiredUndetermined = "required_undetermined";
    public const string OptionsMissing = "options_missing";
    public const string OptionsNotAllowed = "options_not_allowed";
    public const string InvalidPlacement = "invalid_placement";
    public const string PdfFieldMissing = "pdf_field_missing";
    public const string DuplicatePdfField = "duplicate_pdf_field";
    public const string PlacementOutsidePage = "placement_outside_page";

    public static readonly IReadOnlyDictionary<string, string> Messages = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [InvalidField] = "Polje nije u obliku mapiranja.",
        [DuplicateId] = "Dva polja imaju isti identifikator.",
        [LabelMissing] = "Polje nema oznaku.",
        [InvalidSource] = "Izvor polja mora biti profil, ručni unos, „ne traži se“ ili datum koji upisuje server.",
        [UnsupportedType] = "Tip polja nije podržan.",
        [InvalidAuto] = "Samo polje tipa datum sa vrednošću current_date popunjava server.",
        [UnknownProfileKey] = "Ključ profila ne postoji u katalogu.",
        [TypeMismatch] = "Tip polja se razlikuje od tipa ključa u katalogu.",
        [ProfileKeyNotAllowed] = "Samo polje iz profila ima ključ profila.",
        [FieldSlugMissing] = "Polje ručnog unosa nema ispravnu oznaku (mala slova, cifre i _, počinje slovom).",
        [DuplicateFieldSlug] = "Dva polja ručnog unosa imaju istu oznaku.",
        [RequiredUndetermined] = "Nije određeno da li je polje obavezno.",
        [OptionsMissing] = "Polje izbora nema opcije (ili neka opcija nema vrednost i naziv, ili se vrednost ponavlja).",
        [OptionsNotAllowed] = "Polje ovog tipa nema opcije.",
        [InvalidPlacement] = "Mesto upisa nije ispravno zadato.",
        [PdfFieldMissing] = "U PDF-u nema polja sa tim nazivom.",
        [DuplicatePdfField] = "Dva polja mapiranja upisuju u isto polje PDF-a.",
        [PlacementOutsidePage] = "Mesto upisa je van stranice PDF-a.",
    };
}
