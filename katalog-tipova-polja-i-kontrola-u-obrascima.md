# Katalog tipova polja i kontrola u obrascima

Obrasci javnih i privatnih službi sadrže razne tipove polja za unos podataka, zajedno sa pripadajućim pravilima i validacijom. Na osnovu pregleda realnih obrazaca (fakultetskih prijava, zdravstvenih upisa, bankarskih zahteva, potpisivanja pristanka itd.) možemo razvrstati polja i kontrole po sledećim kategorijama: 

- **Tekstualna polja:** Jednolinijska („Name“) i višelinijska („Opis/komentar“) tekstualna polja za unose opštih podataka (ime i prezime, adresa, korisnički tekst). Primer: formular za pritužbu sadrži polja “Ime i prezime”, “Adresa”, “Email” i sl. . 
- **Numerička polja:** Polja koja smeju da sadrže samo cifre ili decimalne vrednosti (npr. JMBG, Matični broj, PIB, postotak, količina, iznos). Na primer, bankarski formular ima polja „Matični broj“, „PIB“ i kontrolu „Šifra pretežne delatnosti“ koja su striktno numerički formati. Posebna podkategorija su *finansijska polja* za valute i procent: mogu imati oznaku „RSD“ ili „%“ i zahtevaju format sa dve decimale. 
- **Posebni formati:** Polja za specijalizovane podatke, npr. *JMBG/lični dokument* (tačno 13 cifara), *broj ličnog dokumenta ili pasoša*, *broj indeksa*, *račun* (IBAN ili br. računa sa slovnim prefiksom). Primer: u obrascu prisustva zdravstvenog događaja piše „JMBG“ i „Zanimanje“ (tekst) pored sebe. 
- **Kontakt podaci:** Polja za *telefon* i *email*. Telefon se često deli na pozivni (npr. +381) i broj ili validira reg. kod. Email se validira formatom „@“ i može biti označen kao obavezno. U obrascu osiguranja vidimo eksplicitno „E-mail adresa (obavezno polje)“ i „Telefon“. 
- **Adresa:** Struktuirana adresa može imati više polja – ulica/kućni broj, mesto, poštanski broj, država. Često su dve adrese („Prebivalište/Sedište“ ili adresa u inostranstvu i u Srbiji) kao u zahtevu ambasade. Poštanski broj i mesto mogu biti zasebni kontrolni atributi. Država se ponekad bira iz liste (dropdown) ili je unapred zadana ako obrazac važi samo za domaće stanovništvo. 

- **Obaveznost i podrazumevane vrednosti:** Svako polje može biti **obavezno** ili *opciono*. Obrascima se često dodaje oznaka *“(obavezno polje)”*, kao kod WSG osiguranja za polje Email i račun. Polja mogu biti *unapred popunjena* (npr. trenutno vreme/šalter oznaka koju ispunjava službenik), *samo-za-čitanje* (npr. broj predmeta, interna napomena) ili zahtevati *eksplicitno potvrđivanje* (čekboks „pročitao sam i slažem se“). Na primer, bankarski obrazac za klijenta ima pismo-pristanak na obradu podataka koje se potvrđuje potpisom podnosioca. 

- **Jedan izbor (radio/dropdown):** Kada treba odabrati tačno jednu stavku, koristi se *radio dugme* ili padajuća lista (combo box). Tipični primer je polje „Vrsta obraćanja: (a) Preporuka, (b) Pritužba“, gde se bira jedan odgovor. U digitalnom UI ovo može biti ili radio grupa ili selekt koji prikazuje sve opcije. JSON protokol za ovo polje može izgledati npr.: 
  ```json
  { "type": "select", "label": "Vrsta obraćanja", "options": ["Preporuka", "Pritužba"], "required": true }
  ``` 
  UI na telefonu bi bila dropdown lista ili radio grupa sa zadatim opcijama. Validacija: mora biti odabrana jedna opcija. 

- **Više izbora (checkbox/multiselect):** Polja u kojima je moguće označiti više stavki su obeležena čekboksovima. Na primer, u obrascu pritužbe lista „Glavni uzrok obraćanja“ ima četiri opcije i može se čekirati više njih ( Odnos/Ponašanje,  Prijem,  Organizacija,  Ostalo). Slično, u zahtevu Dunav Stockbroker-a za informisanje postoji lista „Željeni način obaveštavanja“ (email, na adresu, telefaks) sa mogućnošću označavanja više kanala. JSON primer: 
  ```json
  { "type": "multiselect", "label": "Glavni uzrok", "options": ["Odnos/Ponašanje", "Izvršenje naloga", "Sistem rada", "Ostalo"], "required": false }
  ``` 
  UI: lista čekboksova. Pravilo: može biti označeno 0 ili više opcija, eventualno sa minimalnim/maksimalnim brojem (opisano niže). 

- **Tačno N izbora / Min–Max:** U nekim slučajevima mora se izabrati tačno određeni broj opcija (npr. “označite 2 izborna predmeta”). Ili postoji minimalni/maksimalni limit. Nema direktnog citata iz pronađenih obrazaca za ovakav slučaj, ali koncept je u navedenoj taksonomiji potreban. JSON: 
  ```json
  { "type": "multiselect", "label": "Izborni predmeti", "options": [...], "minSelect": 2, "maxSelect": 4 }
  ``` 
  UI: checkbox lista sa brojačem izabranih opcija. Validacija: provjeriti brojač (>=min, <=max). 

- **Hijerarhijski izbor / Autocomplete:** Kada je lista vrednosti duga ili ima zavisnosti (npr. država→grad, ili pretraga po broju šasije automobila), koristi se *padajući meni sa pretragom* ili „autocomplete“ polje. Jedan primer (izvan izvora) je polje za Grad koji se menja u zavisnosti od izabrane države. JSON: 
  ```json
  { "type": "autocomplete", "label": "Grad", "source": "/api/gradovi?drzava={{drzava_id}}", "required": true }
  ``` 
  UI: polje sa pretragom koje predlaže vrednosti dok korisnik kuca. Pravilo: vrednost mora biti iz kataloga. 

- **Da/Ne i saglasnosti:** Za proste binarne odluke koristi se *radio* sa dve opcije (Da/Ne). Npr. pitanje „Da li ste ranije podnosili pritužbu?“ može imati radio izbor Da/Ne. Takođe, *čekboks* se često koristi za saglasnosti i izjašnjenja („Pročitao sam uputstvo, slažem se sa uslovima“). JSON: 
  ```json
  { "type": "radio", "label": "Saglasan/la sam sa uslovima", "options": ["Da", "Ne"], "required": true }
  ``` 
  UI: dva radio dugmeta ili pojedinačni checkbox za „Pročitao/la sam“. Pravilo: obično mora biti „Da“ za nastavak. 

- **Potpis / pečat:** Obrascima su često potrebna polja za fizički potpis ili inicijale. U PDF-u se ovo može obeležiti kao posebno polje za rukopisni potpis (signature field). U primeru banke, na kraju zahteva piše „Svojeručni potpis“ i „Pečat i potpis ovlašćenog lica“. U digitalnoj verziji to može biti odradjeno kao *polje za unos skeniranog potpisa* ili potvrda („Klikom potvrđujem“). JSON: 
  ```json
  { "type": "signature", "label": "Potpis", "required": true }
  ``` 
  UI: polje za potpis (ili e-potpis). Pravilo: polje mora biti popunjeno. 

- **Uslovna polja i sekcije:** Česta je logika da se određena pitanja pojavljuju samo ako je prethodni odgovor npr. „Da“. Primer: u bankarskom obrascu „Da li planirate platni promet?“ ima odgovore DA/NE. Ako je odabrano DA, pojavljuju se dodatna obavezna polja – npr. kolone sa opsegom iznosa transakcija (do 25k, do 50k itd.). JSON primer: 
  ```json
  [
    { "field": "planirate_transakcije", "type": "radio", "label": "Da li planirate transakcije?", "options": ["Da","Ne"], "required": true },
    { "field": "iznos_transakcija", "type": "select", "label": "Iznos transakcija", "options": ["do 25.000","do 50.000",...], "required": true, "visibleIf": { "planirate_transakcije": "Da" } }
  ]
  ``` 
  UI: nakon odgovora „Da“, ispod se prikaže deo obrasca sa daljim pitanjima. Pravila: „vidljivo ako“ uslov, uz *obaveznost* dodatnih polja kada su vidljiva.  

- **Ponavljajuće grupe / tabele:** Kada obrazac zahteva unos niza stavki (članovi porodice, vozila, prethodni poslovi, kursevi, itd.), koristi se tabela ili *dinamička sekcija* gde se mogu dodavati/redusirati redovi. Na primer, bankarski zahtev za otvaranje računa uključuje *tabelu vlasnika* sa redovima za svakog vlasnika sa ≥25% udela. Takođe, za korisnike kartica u internet bankarstvu (e-banking) obrazac ima do 4 ponovljiva bloka „Korisnik 1…4“ sa imenom, JMBG, brojem telefona, ograničenjem i potpisom. JSON za ponovljivu grupu može biti niz objekata:
  ```json
  {
    "type": "array",
    "label": "Vlasnici (>=25%)",
    "minItems": 1,
    "items": {
      "type": "group",
      "fields": [
        { "field":"ime", "type":"text", "label":"Prezime i ime", "required": true },
        { "field":"jmbg", "type":"text", "label":"Datum i mesto rođenja - JMBG", "required": true },
        { "field":"adresa", "type":"text", "label":"Adresa prebivališta", "required": true },
        { "field":"vlasnistvo", "type":"number", "label":"% vlasništva", "required": true }
      ]
    }
  }
  ``` 
  UI: tabela sa redom za svaki unos (opcija „Dodaj“) ili ponovljiva kartica. Pravilo: minimalan broj redova (npr. bar jedan vlasnik) i validnost svakog reda (JMBG ispravnog formata, %). 

- **Kompleksni odabiri predmeta:** Poseban podskup ponavljajućih podataka su izborni predmeti na fakultetu ili slične kategorije sa pravila. Obično je tu lista mogućih izbora sa atributom ECTS bodova, sa zahtevima kao što su: obavezna grupa predmeta, izbor do N predmeta ukupno, sumiranje ECTS ≤ max, preduslovi među predmetima, zabrane kombinacija, kotizacije, prioriteti ili rang liste, rezervne opcije, raspodela po semestrima, min/maks po grupama. Iako nemamo konkretni PDF primer sa svim tim pravilima, poznati su formulari (npr. za master upis) gde student bira *izborne predmete* i potvrđuje lični izbor. JSON bi sadržao grupu polja sa rangiranim odabirom:
  ```json
  {
    "type": "object", "label": "Izborni predmeti",
    "fields": [
      { "field":"predmet1", "type":"select", "label":"Predmet 1", "options":[...], "required": true },
      { "field":"predmet2", "type":"select", "label":"Predmet 2", "options":[...], "required": true },
      {"type":"number","field":"ectsUkupno","label":"Ukupan ECTS","readOnly":true}
    ],
    "constraints": {
      "maxECTS": 18,
      "prerequisites": [...],
      "maxChoices": 6
    }
  }
  ``` 
  UI: niz dropdown-listi ili liste sa izborom više stavki uz mogućnost rangiranja/određivanja prioriteta (drag&drop ili numerisanje). Validacija: sabiranje ECTS i proveravanje preduvjeta. Primer formulara *“Obrazac za izborne predmete – Master”* sadrži listu praznih mesta za šest predmeta i polje za potpis studenta. 

- **Matrice i rasporedi:** Obrasci mogu da uključe tabele sa više kolona i redova koji predstavljaju mrežu izbora. Primer je radni raspored po danima i smenama (matrica dani×smene), matrica bodova ili raspodela procenata između kategorija. Takođe, postoje obrasci za rangiranje prioriteta – npr. lista kandidata ili rang lista predmeta – gde korisnik unosi numerički prioritet ili percente koje se automatski sumiraju do 100%. JSON može definisati *matrix* tip:
  ```json
  { "type": "matrix", "label": "Raspored smena", "rows": ["Ponedeljak","Utorak",...], "cols": ["Smjena 1","Smjena 2"], "cellType":"boolean" }
  ``` 
  UI: tabela gde se stavljaju čekboksovi ili unose vrednosti. Pravilo: po danu obavezan bar jedan unos, suma smena ne prelazi kapacitet itd. (nema direktnog citata, ali logika se javlja u obrascima poput evidencije radnog vremena ili vođenja tabela rasporeda). 

- **Prilozi/dokumenti:** Nekad se zahteva priložen dokument (dokaz, kopija). Polja za prilog zahtevaju navođenje vrste dokumenta i broj fajlova. Npr. „Prilozi: Uverenje o završenoj školi (pdf, max 2MB)“ i čekboks „Dostavljen prilog“. JSON:
  ```json
  { "type": "file", "label": "Prilog (uvjerenje o diplomiranju)", "accept":".pdf,.jpg", "maxFiles":1, "required": true }
  ``` 
  UI: dugme za dodavanje fajla, indikatori formata/veličine. Pravila: tipovi i veličine dozvoljeni, obavezan barem jedan ako je primenljivo. 

- **Računski izračuni i polja:** U nekim obrascima polje se izračunava automatski (sumiranje, prosek, starost, ukupni bodovi). Primer: formular izbora predmeta može automatski sabrati ECTS bodove izabranih predmeta. JSON:
  ```json
  { "field": "ectsu", "type": "number", "label": "Ukupno ECTS", "formula": "sum(ects_predmet1, ects_predmet2,...)", "readOnly": true }
  ``` 
  UI: nevidljivo ili labela sa vrednošću koja se menja pri unosu ostalih polja. Pravilo: vrednost je derivat, ne unosi je korisnik. 

- **Administrativna i pomoćna polja:** Obrazac često sadrži i polja za službene upotrebe: broj predmeta, pečat, napomene službenika (read-only), kao i sekcije za drugog podnosioca (npr. ako je zastupnik). Na primer, u zahtevu za račun na kraju piše „Broj pritužbe“ i „Potpis službenika“ koje popunjava banka, ne građanin. Takođe, mogu postojati polja „Zastupnik/stari roditelj“ ili „Adresa za dostavu“ različita od prijavljenog prebivališta. Obično su to opcioni tekstualni blokovi.

- **PDF i DOCX specifičnosti:** U PDF akroformama polja imaju svoje tipove: `Text`, `Checkbox`, `Radio Button`, `Combo Box`, `List Box`, `Signature`. Staticki PDF (nacrtani šablon) nema ova polja. Neki PDF obrasci sadrže *XFA* formate (dinamičko popunjavanje). U DOCX obrascima koriste se *content controls* (plain/rich text, dropdown, check box, repeating section). Kod mapiranja treba obratiti pažnju da se kontrole spoje sa semantičkim tipom: npr. checkbox u PDF-u može odgovarati polju „multiselect“ u protokolu. 

U nastavku su dati primeri JSON struktura za svaki tip polja i pravila. Minimalan set tipova koje predlažemo uključuje:
- **Tekst** (`string`) sa pravcem (`text`, `email`, `tel`, `textarea` itd.), sa atributima `required`, `pattern`.
- **Numerički** (`integer`, `number`) sa opsegom, decimalama, formatom `currency` ili `percent`.
- **Datum/vreme** (`date`, `time`, `datetime`) sa formatom i opsegom (npr. budućnost/dozvoljena vrednost).
- **Izbor jedno** (`select`/`radio`).
- **Izbor više** (`multiselect`/`checkbox`).
- **Boolean** (`boolean`) za Da/Ne.
- **File** (`file`) za priloge.
- **Array/Group** za ponavljanja sa obrascem unutar (kao objekat ili niz objekata).
- **Matrix/Grid** za složenije tabele izbora.
- **Signature** (digitalni potpis/polje potpisa).
Ovo pokriva statičke i logičke osobine bez potrebe za proširenjem kad se pojavi komplikovan obrazac. 

## Primeri obrazaca

### 1. Jednostavan administrativni obrazac
**Obrazac „Zahtjev stranke“ (Ambasada)**: sadrži tipična tekstualna polja i jedan dropdown. Polja: *Ime i prezime*, *Adresa i mesto u Švedskoj*, *Adresa i mesto u Srbiji*, *Broj telefona*, *Vrsta tražene usluge*, *Datum*, *Mejl adresa*. Ovo su tekst i telefon plus jedan izbor (vrsta usluge). JSON fragment:
```json
[
  { "field":"ime", "type":"text", "label":"Ime i prezime", "required":true },
  { "field":"adresa_svedska", "type":"text", "label":"Adresa u Švedskoj", "required":false },
  { "field":"adresa_srbija", "type":"text", "label":"Adresa u Srbiji", "required":false },
  { "field":"telefon", "type":"tel", "label":"Broj telefona", "pattern":"^\\+?[0-9]{6,15}$"},
  { "field":"usluga", "type":"select", "label":"Vrsta usluge", "options":["Konzularni akt","Info"], "required":true},
  { "field":"datum", "type":"date", "label":"Datum", "required":true},
  { "field":"email", "type":"email", "label":"Mejl adresa", "required":true}
]
```
**UI:** Na telefonu – običan formular. Polja teksta, selekt za uslugu (dropdown), kalendar za datum. Datum se može unapred postaviti na današnji, ali korisnik može izmeniti. *Obavezna* su ime, usluga, datum, mejl (naznačeno u uputstvu ili vizuelno). Primer iz Ambasade pokazuje stil ispisa tih polja. Validacija: ime ne sme biti prazno, telefon da zadovoljava format, mejl da je validan, datumi u rimskim granicama.

### 2. Obrazac sa uslovnim sekcijama i ponavljanjem
**Primer: „Zahtjev za socijalnu pomoć“ (fiktivno):** Obrazac za državnu socijalnu pomoć. Sadrži: osnovne podatke podnosioca (jednolinijski tekst za ime, JMBG, adresa, telefon), zatim *porodični status* sa pitanjem „Da li imate supružnika?“ (Da/Ne radio). Ako je Da, prikazuju se polja za podatke supružnika (ime, JMBG, plata). Zatim sekcija „Članovi porodice“ – tabela u kojoj se unose članovi domaćinstva (ime, srodstvo, JMBG, primanja). Pored toga, ima polja za izjave („Da li ste dali sve podatke istiniti?“ čekboks i elektronski potpis). JSON primer dela strukture:
```json
[
  { "field":"ime", "type":"text", "label":"Ime i prezime", "required":true },
  { "field":"jmbg", "type":"text", "label":"JMBG", "pattern":"^[0-9]{13}$", "required":true },
  { "field":"adresa", "type":"text", "label":"Adresa prebivališta", "required":true },
  { "field":"suprug_pitanje", "type":"radio", "label":"Imate li supružnika?", "options":["Da","Ne"], "required":true },
  { "field":"suprug", "type":"group", "label":"Podaci o supružniku", "visibleIf":{"suprug_pitanje":"Da"},
    "fields": [
      { "field":"suprug_ime", "type":"text", "label":"Ime i prezime supružnika", "required":true },
      { "field":"suprug_jmbg", "type":"text", "label":"JMBG supružnika", "pattern":"^[0-9]{13}$", "required":true },
      { "field":"suprug_plata", "type":"number", "label":"Mesečna plata supružnika", "required":true }
    ]
  },
  { "field":"porodica", "type":"array", "label":"Članovi porodice", "minItems":0,
    "items":{
      "type":"group",
      "fields":[
        { "field":"cime", "type":"text", "label":"Ime i prezime", "required":true },
        { "field":"srodstvo", "type":"text", "label":"Srodstvo", "required":true },
        { "field":"cjmbg", "type":"text", "label":"JMBG", "pattern":"^[0-9]{13}$", "required":true },
        { "field":"primanja", "type":"number", "label":"Mesečna primanja", "required":true }
      ]
    }
  },
  { "field":"saglasnost", "type":"checkbox", "label":"Izjavljujem da su podaci tačni", "options":["Čitam i potvrđujem"], "required":true },
  { "field":"potpis", "type":"signature", "label":"Potpis podnosioca", "required":true }
]
```
**UI:** Sekcija sa osnovnim poljima (ime, JMBG, adresa), zatim radio grupom „Da/Ne“. Ako je odabrano „Da“, ispod se pojavi grupa polja za supružnika (vidljivo „Ako Da“ uslov). Sekcija „Članovi porodice“ je tabela sa mogućnošću dodavanja novog reda („+“). Svaki red zahteva 3-4 kolone. Na kraju je čekboks saglasnosti i polje za digitalni potpis. Pravila validacije: JMBG i plata moraju biti pozitivni brojevi, polja u vidljivoj grupi supružnika su obavezna samo ako je suprug označen, broj članova porodice može biti nula ili više (dodatni članovi se ručno dodaju). Ovakav obrazac kombinuje sve pomenute tipove i logiku: uslovno prikazivanje, minimum/maximum članova, saglasnost i potpis. 

### 3. Obrazac izbora izbornih predmeta
**Primer: „Prijava izbornih predmeta“ na fakultetu:** Student bira više izbornih predmeta u okviru ograničenih ECTS bodova. Polja: *Osnovni podaci studenta* (ime, indeks, JMBG, adresu i sl. – popunjeno iz baze), zatim *Izbor predmeta*. Pretpostavimo da student može izabrati najviše 18 ECTS. Lista ponuđenih predmeta je duži niz sa podacima (naziv, ECTS, preduslov). UI može biti *tabela* gde za svaki predmet student stavlja redni broj prioriteta ili kvačicu; alternativno, niz `select` menija. JSON model (primer sa dvije grupe):
```json
[
  { "field":"studentIme", "type":"text", "label":"Student", "readOnly":true },
  { "field":"studentIndex", "type":"text", "label":"Broj indeksa", "readOnly":true },
  { "type":"group", "label":"Grupa A (Osnovni predmeti, moraju svi da se slušaju)",
    "fields": [
      { "field":"A1", "type":"select", "label":"Predmet A1", "options":["Predmet A1","Predmet A2"], "required":true },
      { "field":"A2", "type":"select", "label":"Predmet A2", "options":["Predmet B1","Predmet B2"], "required":true }
    ]
  },
  { "type":"group", "label":"Grupa B (Izborni, najmanje 0, najviše 3 predmeta)",
    "fields": [
      { "field":"B1", "type":"select", "label":"Izborni 1", "options":["Predmet C","Predmet D","Predmet E"], "required":false },
      { "field":"B2", "type":"select", "label":"Izborni 2", "options":["Predmet C","Predmet D","Predmet E"], "required":false },
      { "field":"B3", "type":"select", "label":"Izborni 3", "options":["Predmet C","Predmet D","Predmet E"], "required":false }
    ],
    "constraints": { "maxSelections": 3 }
  },
  { "field":"ukupnoEcts", "type":"number", "label":"Ukupno ECTS", "readOnly":true, "formula":"sum(B1.ects, B2.ects, B3.ects)" }
]
```
**UI:** Grupa A prikazuje obavezne predmete u tabeli. Grupa B je niz dropdown menija („Izborni 1, 2, 3“) sa opcijama predmeta. Ispod može biti polje ili labela koja računa „Ukupno ECTS“. Pravilo: *max 3 izborne*, suma ECTS ≤18, obavezno popuniti polja iz Grupe A. Ovakav obrazac bio bi analogan polju „Svojim potpisom potvrđujem izbor navedenih predmeta“, ali digitalno bi se proveravao broj izabranih i suma ECTS.

### 4. Obrazac sa tabelom/rangiranjem
**Primer: „Mapa ovlašćenja“ u poslovanju banke:** U digitalnom bankarstvu se javljaju obrasci za dodelu ovlašćenja. U njima je matrica (tabela) gde je svaki red jedan zaposleni a kolone su nivoi prava ili opcija (Administracija, Unos naloga, Potpisivanje, itd.). Prikaz: četiri osobe (redovi 1–4) imaju kolone za naznačavanje nivoa. U štampanom obrascu se svaki nivo označava križićem. JSON pojednostavljen:
```json
{
  "type":"matrix",
  "label":"Ovlašćenja u e-bankingu",
  "rows": ["Korisnik 1","Korisnik 2","Korisnik 3","Korisnik 4"],
  "cols": ["Administracija","Unos","Potpisivanje","Slanje","Pregled"],
  "cellType": "boolean",
  "required": true
}
```
UI: tabela sa redom po korisniku i pet kolona čekboksova (ili radio ako je jedan nivo po osobi). Pravila: svaka osoba mora imati bar jednog od deset mogućih nivoa, postoji opcija *jedan* protivpotpis („Single signature“ checkbox) sa „Da/Ne“, kao u obrascu. Ovaj primer ilustruje složenu matrice raspodele prava – slične obrasce naći ćemo u IT-sigurnosnim postavkama i odobravanju elektronskih naloga. 

**Izvori:** Primeri polja i obrazaca uzeti su iz stvarnih dokumenata banaka i javnih ustanova (npr. formular pritužbe Star Finance, formular zahteva banke, prijava osiguranja, „Zahtjev stranke“ Ambasade). Oni potvrđuju raznovrsnost tipova (tekst, broj, datum, izbor) i pravila (obaveznost, uslovi, ponavljanje) opisanih u katalozima. U svakoj sekciji iznad su dati i JSON/YAML primeri protokola koji pokrivaju detektovane vrste polja i ograničenja, što omogućava izgradnju interaktivnog popunjavanja i generisanje gotovih popunjenih dokumenata. 

