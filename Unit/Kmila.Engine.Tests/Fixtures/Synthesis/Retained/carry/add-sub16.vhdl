-- Ejerce: sumador/restador de 16 bits con acarreo de salida y desbordamiento con signo (cadena de acarreo de ancho medio).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity ca_addsub16 is
  port (
    a        : in  std_logic_vector(15 downto 0);
    b        : in  std_logic_vector(15 downto 0);
    sub      : in  std_logic;
    result   : out std_logic_vector(15 downto 0);
    carry    : out std_logic;
    overflow : out std_logic
  );
end entity ca_addsub16;

architecture rtl of ca_addsub16 is
  signal sum17 : unsigned(16 downto 0);
  signal b_eff : std_logic_vector(15 downto 0);
  signal cin   : unsigned(0 downto 0);
begin
  b_eff  <= not b when sub = '1' else b;
  cin(0) <= sub;
  sum17 <= unsigned('0' & a) + unsigned('0' & b_eff) + cin;

  result   <= std_logic_vector(sum17(15 downto 0));
  carry    <= sum17(16);
  overflow <= (a(15) xnor b_eff(15)) and (a(15) xor sum17(15));
end architecture rtl;
