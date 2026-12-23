library ieee; use ieee.std_logic_1164.all;
entity av is end entity;
architecture a of av is begin
 process
  variable v : std_logic_vector(3 downto 0) := "0000";
  variable w : std_logic := '0';
  variable i : integer := 1;
 begin
  (v(i), w) := std_logic_vector'("11");
  wait;
 end process;
end architecture;
