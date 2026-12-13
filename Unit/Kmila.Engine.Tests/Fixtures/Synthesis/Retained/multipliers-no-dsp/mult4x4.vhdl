-- Ejerce: multiplicador sin signo 4x4 -> 8 bits con entradas y salida registradas (iCE40 HX sin DSP: se hace con LUT).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity mu_mult4x4 is
  port (
    clk : in  std_logic;
    a   : in  unsigned(3 downto 0);
    b   : in  unsigned(3 downto 0);
    p   : out unsigned(7 downto 0)
  );
end entity mu_mult4x4;

architecture rtl of mu_mult4x4 is
  signal ra, rb : unsigned(3 downto 0) := (others => '0');
begin
  process (clk)
  begin
    if rising_edge(clk) then
      ra <= a;
      rb <= b;
      p  <= ra * rb;
    end if;
  end process;
end architecture rtl;
