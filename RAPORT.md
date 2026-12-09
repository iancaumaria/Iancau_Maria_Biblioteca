## 1\. Întrebarea

1 Câte evaluări îi trebuie modelului de recomandare? (curba de învățare) RMSE

## 2\. Rezultatele

Total evaluări în baza de date: **6599** (împărțite în 80% antrenare = **5270** evaluări și 20% test fix = **1329** evaluări, cu `seed: 1`).

| Configurația | Rezultate |
| - | - |
| C1 | **100% din setul de antrenare (Referință):** 5270 evaluări folosite → **RMSE = 0.7196** |
| C2 | **20% din setul de antrenare (Date puține):** 1054 evaluări folosite → **RMSE = 1.2071** |
| C3 | **60% din setul de antrenare (Intermediar):** 3162 evaluări folosite → **RMSE = 0.9151** |

## 3\. Concluzia și implementarea

* Configurația aleasă: `C1 – 100% din setul de antrenare (5270 evaluări)` · **de ce:** Această configurație obține cel mai mic **RMSE (0.7196)** pe setul fix de testare, comparativ cu `C2` (20% date → RMSE = 1.2071, eroare foarte mare cauzată de sub-antrenare / *cold-start* pe matricea rară utilizator–carte) și `C3` (60% date → RMSE = 0.9151). Curba de învățare arată o scădere constantă și semnificativă a erorii odată cu creșterea volumului de date (de la 1.2071 la 0.9151 și apoi la 0.7196), confirmând că modelul de factorizare matriceală are nevoie de întregul set disponibil (~5000+ evaluări) pentru predicții precise ale ratingurilor. ] · de ce: \[ ]
* Unde este implementată în aplicație: 
* **Antrenarea și experimentul pentru curba de învățare:** `Biblioteca/Services/RecommenderTrainer.cs` (metodele `TrainAsync` și `RunExperimentAsync`, care salvează modelul antrenat în `Biblioteca/MLModels/BookRecommender.zip`).
  * **Interfața web și acțiunile de administrare:** `Biblioteca/Controllers/AdminController.cs` (`ImportRatings`, `Retrain`, `RunExperiment`) și pagina `Biblioteca/Views/Admin/Index.cshtml` (ruta `/Admin`).

## 4\. Folosirea AI

* Instrumente folosite: Gemini
* La ce pași: Validarea rezultatelor obținute în experiment și clarificarea unor mesaje de eroare punctuale la rularea locală (migrări Entity Framework / Git).



