// Offline only. One private stdin/stdout pipe per listening session.
// Request: number of signed 16-bit samples, then 16 kHz mono PCM (little endian).
// Response: mean token confidence, no-speech probability, then UTF-8 text.
#include "whisper.h"
#include <algorithm>
#include <cmath>
#include <cstdio>
#include <cstdint>
#include <string>
#include <vector>
#include <io.h>
#include <fcntl.h>

int main() {
    _setmode(_fileno(stdin), _O_BINARY);
    auto settings = whisper_context_default_params();
    settings.use_gpu = false;
    auto *ctx = whisper_init_from_file_with_params("base.en.bin", settings);
    if (!ctx) return 2;
    auto options = whisper_full_default_params(WHISPER_SAMPLING_GREEDY);
    options.language = "en";
    options.n_threads = 4;
    options.no_context = true;
    options.no_timestamps = true;
    options.single_segment = true;
    options.suppress_nst = true;
    options.temperature_inc = 0;
    options.greedy.best_of = 1;
    options.initial_prompt = "Windows apps: Brave, Chrome, Edge, YouTube, Freefall, Notepad, Calculator, Photoshop.";
    options.print_realtime = options.print_progress = options.print_timestamps = options.print_special = false;
    std::puts("ready");
    std::fflush(stdout);
    uint32_t count;
    while (std::fread(&count,sizeof(count),1,stdin) == 1) {
        if (!count || count > 16000*30) break;
        std::vector<int16_t> pcm(count);
        if (std::fread(pcm.data(),2,count,stdin) != count) break;
        int peak=1;
        for (auto sample:pcm) peak=std::max(peak,std::abs(int(sample)));
        const float gain = std::min(12.0f, 24000.0f/peak)/32768.0f;
        std::vector<float> audio(count+4000);
        for (uint32_t i=0;i<count;i++) audio[i]=pcm[i]*gain;
        options.audio_ctx=std::min(1500, std::max(384, int(audio.size()/320)+160));
        if (whisper_full(ctx,options,audio.data(),int(audio.size()))!=0) break;
        std::string words;
        float sum=0, quiet=1;
        int tokens=0;
        for (int i=0;i<whisper_full_n_segments(ctx);++i) {
            words+=whisper_full_get_segment_text(ctx,i);
            quiet=std::min(quiet,whisper_full_get_segment_no_speech_prob(ctx,i));
            for(int j=0;j<whisper_full_n_tokens(ctx,i);++j){
                if(whisper_full_get_token_id(ctx,i,j)>=whisper_token_eot(ctx)) continue;
                sum+=whisper_full_get_token_p(ctx,i,j);
                ++tokens;
            }
        }
        for(auto &c:words) if(static_cast<unsigned char>(c)<32)c=' ';
        std::printf("%.4f %.4f %s\n",tokens?sum/tokens:0.0f,quiet,words.c_str());
        std::fflush(stdout);
    }
    whisper_free(ctx);
    return 0;
}
