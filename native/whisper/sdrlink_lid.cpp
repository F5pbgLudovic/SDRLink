// Détection de la langue parlée pour le scan de SDRLink (1.74), hors ligne, avec whisper.cpp (MIT, ggml-org).
// Seule la détection de langue de Whisper est utilisée (pas de transcription) : un passage de l'encodeur sur le son
// (16 kHz mono, 30 s au plus) puis les probabilités des 99 langues.
#include <cstdio>
#include <cstring>
#include <vector>
#include "whisper.h"

namespace {

struct FileLoader { FILE * f; };

size_t ld_read(void * ctx, void * out, size_t n) { return fread(out, 1, n, static_cast<FileLoader *>(ctx)->f); }
bool ld_eof(void * ctx) { return feof(static_cast<FileLoader *>(ctx)->f) != 0; }
void ld_close(void * ctx) { FileLoader * l = static_cast<FileLoader *>(ctx); if (l->f) fclose(l->f); l->f = nullptr; }

void quiet_log(enum ggml_log_level, const char *, void *) {}

} // namespace

extern "C" {

// Ouvre le modèle (chemin en UTF-16 : accents permis). nullptr si le fichier manque ou n'est pas un modèle Whisper.
__declspec(dllexport) void * __cdecl lid_open(const wchar_t * path)
{
    whisper_log_set(quiet_log, nullptr);
    FileLoader fl = { _wfopen(path, L"rb") };
    if (!fl.f) return nullptr;
    whisper_model_loader ml;
    ml.context = &fl;
    ml.read = ld_read;
    ml.eof = ld_eof;
    ml.close = ld_close;
    whisper_context_params cp = whisper_context_default_params();
    cp.use_gpu = false;
    cp.flash_attn = false;
    whisper_context * ctx = whisper_init_with_params(&ml, cp);
    if (fl.f) fclose(fl.f);
    if (ctx && !whisper_is_multilingual(ctx)) { whisper_free(ctx); return nullptr; }   // modèle « .en » : anglais seul
    return ctx;
}

__declspec(dllexport) void __cdecl lid_close(void * ctx)
{
    if (ctx) whisper_free(static_cast<whisper_context *>(ctx));
}

// Langue la plus probable du son (16 kHz mono, -1..1). lang (8 octets) = code ISO 639-1 ("fr"), best = sa probabilité,
// want = probabilité de la langue « target » (code ISO, "" : non demandée). Renvoie 0, ou un code d'erreur négatif.
__declspec(dllexport) int __cdecl lid_detect(void * ctx, const float * pcm, int n, int threads, const char * target,
                                             char * lang, float * best, float * want)
{
    if (!ctx || !pcm || n <= 0) return -1;
    whisper_context * w = static_cast<whisper_context *>(ctx);
    if (threads < 1) threads = 1;
    if (whisper_pcm_to_mel(w, pcm, n, threads) != 0) return -2;
    std::vector<float> probs(whisper_lang_max_id() + 1, 0.0f);
    int id = whisper_lang_auto_detect(w, 0, threads, probs.data());
    if (id < 0) return -3;
    const char * s = whisper_lang_str(id);
    std::snprintf(lang, 8, "%s", s ? s : "");
    if (best) *best = probs[id];
    if (want)
    {
        *want = 0;
        int t = target && *target ? whisper_lang_id(target) : -1;
        if (t >= 0 && t < (int)probs.size()) *want = probs[t];
    }
    return 0;
}

} // extern "C"
