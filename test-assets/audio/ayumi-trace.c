#include <stdio.h>

/* Include unmodified upstream so the diagnostic can clock its private mixer. */
#include "ayumi.c"

static void write_register(struct ayumi* ay, int regs[], int reg, int value) {
  regs[reg] = value;
  if (reg < 6) {
    int channel = reg / 2;
    ayumi_set_tone(ay, channel, regs[2 * channel] | ((regs[2 * channel + 1] & 15) << 8));
  } else if (reg == 6) {
    ayumi_set_noise(ay, value);
  } else if (reg >= 7 && reg <= 10) {
    for (int channel = 0; channel < 3; channel++) {
      ayumi_set_mixer(ay, channel, regs[7] >> channel, regs[7] >> (channel + 3),
          (regs[8 + channel] >> 4) & 1);
      ayumi_set_volume(ay, channel, regs[8 + channel]);
    }
  } else if (reg == 11 || reg == 12) {
    ayumi_set_envelope(ay, regs[11] | (regs[12] << 8));
  } else if (reg == 13) {
    ayumi_set_envelope_shape(ay, value);
  }
}

int main(int argc, char** argv) {
  struct ayumi ay;
  int regs[16] = {0};
  int tstate, reg, value;
  FILE* input = argc == 2 ? fopen(argv[1], "r") : NULL;
#ifdef __EMSCRIPTEN__
  /* Node can expose the write file as stdin instead of mounting a host path. */
  if (argc == 1) input = stdin;
#endif
  if (!input || !ayumi_configure(&ay, 0, 1792000, 48000)) return 1;
  int read = fscanf(input, "%d %d %d", &tstate, &reg, &value);
  puts("tick,tstate,tone_a,noise_lfsr,envelope");
  for (int tick = 0; tick < 800; tick++) {
    while (read == 3 && tstate <= 16 * tick) {
      if (tstate != 16 * tick || reg < 0 || reg > 15 || value < 0 || value > 255) return 2;
      write_register(&ay, regs, reg, value);
      read = fscanf(input, "%d %d %d", &tstate, &reg, &value);
    }
    update_mixer(&ay);
    printf("%d,%d,%d,%d,%d\n", tick, 16 * tick, ay.channels[0].tone, ay.noise, ay.envelope / 2);
  }
  if (ferror(input) || read != EOF) return 2;
  fclose(input);
  return 0;
}
